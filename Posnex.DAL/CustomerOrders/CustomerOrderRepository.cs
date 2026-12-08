using Microsoft.EntityFrameworkCore;
using Npgsql;
using Posnex.BLL.Catalog;
using Posnex.BLL.CustomerOrders;
using Posnex.DAL.Persistence;
using Posnex.Entities;

namespace Posnex.DAL.CustomerOrders;

public sealed class CustomerOrderRepository(PosnexDbContext dbContext) : ICustomerOrderRepository
{
    private const int HistoryLimit = 200;

    public Task<Business?> GetOwnedBusinessAsync(Guid businessId, Guid userId, CancellationToken cancellationToken) =>
        dbContext.Businesses.FirstOrDefaultAsync(business => business.Id == businessId
            && business.Memberships.Any(membership => membership.UserId == userId
                && membership.IsActive && membership.Role == BusinessRole.Owner), cancellationToken);

    public Task<Business?> GetBusinessByCodeAsync(string code, CancellationToken cancellationToken) =>
        dbContext.Businesses.AsNoTracking()
            .FirstOrDefaultAsync(business => business.OrderLinkCode == code, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);

    public async Task<IReadOnlyList<PublicMenuProduct>> ListMenuAsync(
        Guid businessId, int maximumQuantity, CancellationToken cancellationToken) =>
        await dbContext.Products.AsNoTracking()
            .Where(product => product.BusinessId == businessId && product.IsActive)
            .OrderBy(product => product.Category.Name).ThenBy(product => product.Name)
            .Select(product => new PublicMenuProduct(product.Id, product.Name, product.Brand, product.Category.Name,
                product.Price, product.ImageUrl,
                product.TrackStock && product.Stock < maximumQuantity ? product.Stock : maximumQuantity))
            .ToListAsync(cancellationToken);

    public Task<Order?> GetByClientRequestIdAsync(
        Guid businessId, Guid clientRequestId, CancellationToken cancellationToken) =>
        dbContext.Orders.AsNoTracking().Include(order => order.Items).FirstOrDefaultAsync(
            order => order.BusinessId == businessId && order.ClientRequestId == clientRequestId, cancellationToken);

    public async Task<(Order Order, string BusinessName)?> GetByGuestTokenAsync(
        Guid guestToken, CancellationToken cancellationToken)
    {
        var order = await dbContext.Orders.AsNoTracking().Include(value => value.Items)
            .FirstOrDefaultAsync(value => value.GuestToken == guestToken, cancellationToken);
        if (order is null) return null;
        // El cliente conserva su comprobante aunque el negocio se elimine.
        var name = await dbContext.Businesses.IgnoreQueryFilters().Where(business => business.Id == order.BusinessId)
            .Select(business => business.Name).SingleAsync(cancellationToken);
        return (order, name);
    }

    public async Task<Order> CreateAsync(
        Guid businessId, CreateGuestOrderCommand command, TransferAccount? transferTo, string? pickupAddress,
        CancellationToken cancellationToken)
    {
        try
        {
            var now = DateTimeOffset.UtcNow;
            var order = Order.CreateGuest(businessId, command.ClientRequestId, $"P-{now:yyyyMMdd}-{Guid.NewGuid():N}"[..31],
                command.CustomerName, command.CustomerPhone, command.Address, command.Note, now, transferTo, pickupAddress);

            var ids = command.Items.Select(item => item.ProductId).ToArray();
            var products = await dbContext.Products.AsNoTracking()
                .Where(product => product.BusinessId == businessId && product.IsActive && ids.Contains(product.Id))
                .ToDictionaryAsync(product => product.Id, cancellationToken);
            foreach (var item in command.Items)
            {
                if (!products.TryGetValue(item.ProductId, out var product))
                    throw new CatalogValidationException("Uno de los productos ya no está disponible. Vuelve a cargar el menú.");
                EnsureStock(product, item.Quantity);
                order.AddGuestItem(product, item.Quantity);
            }
            if (order.Total <= 0)
                throw new CatalogValidationException("El total del pedido debe ser mayor que cero.");

            // Las existencias se descuentan al aceptar: un pedido sin aceptar no aparta mercancía.
            dbContext.Orders.Add(order);
            await dbContext.SaveChangesAsync(cancellationToken);
            return order;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        })
        {
            // Otra solicitud idéntica se registró primero: se devuelve ese pedido.
            dbContext.ChangeTracker.Clear();
            return await GetByClientRequestIdAsync(businessId, command.ClientRequestId, cancellationToken)
                ?? throw new InvalidOperationException("No se pudo registrar el pedido.", exception);
        }
    }

    public async Task<IReadOnlyList<Order>> ListAsync(Guid businessId, CancellationToken cancellationToken) =>
        await GuestOrders(businessId)
            .OrderByDescending(order => order.CreatedAt).ThenBy(order => order.Id)
            .Take(HistoryLimit).ToListAsync(cancellationToken);

    public Task<Order?> GetAsync(Guid businessId, Guid orderId, CancellationToken cancellationToken) =>
        GuestOrders(businessId).FirstOrDefaultAsync(order => order.Id == orderId, cancellationToken);

    public Task<OrderChange?> AcceptAsync(
        Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken) =>
        ChangeAsync(businessId, orderId, async (order, now) =>
        {
            if (order.Status is "confirmed" or "completed") return false;
            if (order.Status == "cancelled") throw new CatalogValidationException("Este pedido ya fue cancelado.");
            await MoveStockAsync(order, userId, -1, $"Pedido {order.Folio}", now, cancellationToken);
            order.Accept(now);
            return true;
        }, cancellationToken);

    public Task<OrderChange?> CancelAsync(
        Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken) =>
        ChangeAsync(businessId, orderId, async (order, now) =>
        {
            if (order.Status == "cancelled") return false;
            if (order.Status == "completed") throw new CatalogValidationException("Este pedido ya fue entregado.");
            if (order.AcceptedAt is not null)
                await MoveStockAsync(order, userId, 1, $"Cancelación de pedido {order.Folio}", now, cancellationToken);
            order.ChangeStatus("cancelled", now);
            return true;
        }, cancellationToken);

    /// <summary>Cierra el pedido entregado y registra el efectivo que recibió el negocio.</summary>
    public Task<OrderChange?> CompleteAsync(Guid businessId, Guid orderId, CancellationToken cancellationToken) =>
        ChangeAsync(businessId, orderId, (order, now) =>
        {
            if (order.Status == "completed") return Task.FromResult(false);
            if (order.Status != "confirmed")
                throw new CatalogValidationException("Acepta el pedido antes de marcarlo como entregado.");
            if (order.PaymentMethod == OnlinePayment.Transfer)
            {
                // La transferencia ya quedó registrada como pago al confirmarla.
                if (order.PaymentStatus != OnlinePayment.Confirmed)
                    throw new CatalogValidationException("Confirma la transferencia antes de marcar el pedido como entregado.");
                order.ChangeStatus("completed", now);
                return Task.FromResult(true);
            }
            var payment = new OrderPayment(order.Id, "cash", order.Total, null, now);
            order.AddPayment(payment);
            dbContext.OrderPayments.Add(payment);
            order.ChangeStatus("completed", now);
            return Task.FromResult(true);
        }, cancellationToken);

    public async Task<(Order Order, string BusinessName)?> SaveReceiptAsync(
        Guid guestToken, string contentType, byte[] content, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var order = await dbContext.Orders.FromSqlInterpolated(
                $"SELECT * FROM orders WHERE guest_token = {guestToken} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (order is null) return null;
        await dbContext.Entry(order).Collection(value => value.Items).LoadAsync(cancellationToken);

        if (order.PaymentMethod != OnlinePayment.Transfer)
            throw new CatalogValidationException("Este pedido se paga en efectivo al recibirlo.");
        if (order.Status is "cancelled" or "completed")
            throw new CatalogValidationException("Este pedido ya terminó; no se puede cambiar su comprobante.");
        if (order.PaymentStatus == OnlinePayment.Confirmed)
            throw new CatalogValidationException("El negocio ya confirmó tu pago.");

        var now = DateTimeOffset.UtcNow;
        var receipt = await dbContext.PaymentReceipts.FirstOrDefaultAsync(value => value.OrderId == order.Id, cancellationToken);
        if (receipt is null) dbContext.PaymentReceipts.Add(new PaymentReceipt(order.Id, contentType, content, now));
        else receipt.Replace(contentType, content, now);
        order.ReceivePaymentProof(now);

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var name = await dbContext.Businesses.IgnoreQueryFilters().Where(business => business.Id == order.BusinessId)
            .Select(business => business.Name).SingleAsync(cancellationToken);
        return (order, name);
    }

    public Task<PaymentReceipt?> GetReceiptAsync(Guid businessId, Guid orderId, CancellationToken cancellationToken) =>
        dbContext.PaymentReceipts.AsNoTracking().FirstOrDefaultAsync(receipt => receipt.OrderId == orderId
            && dbContext.Orders.Any(order => order.Id == orderId && order.BusinessId == businessId && order.GuestToken != null),
            cancellationToken);

    public Task<OrderChange?> ConfirmTransferAsync(Guid businessId, Guid orderId, CancellationToken cancellationToken) =>
        ChangeAsync(businessId, orderId, (order, now) =>
        {
            if (order.PaymentStatus == OnlinePayment.Confirmed) return Task.FromResult(false);
            EnsureReviewable(order);
            dbContext.OrderPayments.Add(order.ConfirmTransfer(now));
            return Task.FromResult(true);
        }, cancellationToken);

    public Task<OrderChange?> RejectTransferAsync(
        Guid businessId, Guid orderId, string reason, CancellationToken cancellationToken) =>
        ChangeAsync(businessId, orderId, (order, now) =>
        {
            if (order.PaymentStatus == OnlinePayment.Rejected && order.PaymentRejectionReason == reason)
                return Task.FromResult(false);
            EnsureReviewable(order);
            order.RejectTransfer(reason, now);
            return Task.FromResult(true);
        }, cancellationToken);

    private static void EnsureReviewable(Order order)
    {
        if (order.PaymentMethod != OnlinePayment.Transfer)
            throw new CatalogValidationException("Este pedido se paga en efectivo.");
        if (order.Status == "cancelled") throw new CatalogValidationException("Este pedido ya fue cancelado.");
        if (order.PaymentStatus != OnlinePayment.InReview)
            throw new CatalogValidationException(order.PaymentStatus == OnlinePayment.Confirmed
                ? "Esta transferencia ya fue confirmada."
                : "El cliente todavía no sube un comprobante nuevo.");
    }

    private IQueryable<Order> GuestOrders(Guid businessId) =>
        dbContext.Orders.AsNoTracking().Include(order => order.Items)
            .Where(order => order.BusinessId == businessId && order.GuestToken != null);

    /// <summary>Bloquea el pedido para que dos dispositivos del negocio no lo procesen a la vez.</summary>
    private async Task<OrderChange?> ChangeAsync(
        Guid businessId, Guid orderId, Func<Order, DateTimeOffset, Task<bool>> change, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var order = await dbContext.Orders.FromSqlInterpolated(
                $"SELECT * FROM orders WHERE id = {orderId} AND business_id = {businessId} AND guest_token IS NOT NULL FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (order is null) return null;
        await dbContext.Entry(order).Collection(value => value.Items).LoadAsync(cancellationToken);
        await dbContext.Entry(order).Collection(value => value.Payments).LoadAsync(cancellationToken);

        var changed = await change(order, DateTimeOffset.UtcNow);
        if (changed)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        return new OrderChange(order, changed);
    }

    private async Task MoveStockAsync(
        Order order, Guid userId, int direction, string note, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // Se bloquean en orden de ID, igual que en ventas y compras, para evitar bloqueos cruzados.
        foreach (var item in order.Items.OrderBy(item => item.ProductId))
        {
            var product = await dbContext.Products
                .FromSqlInterpolated($"SELECT * FROM products WHERE id = {item.ProductId} AND business_id = {order.BusinessId} FOR UPDATE")
                .IgnoreQueryFilters().SingleAsync(cancellationToken);
            if (!product.TrackStock) continue;
            if (direction < 0) EnsureStock(product, item.Quantity);
            var delta = direction * item.Quantity;
            var before = product.ApplyStockDelta(delta, now);
            dbContext.StockMovements.Add(new StockMovement(Guid.NewGuid(), order.BusinessId, product.Id, userId,
                delta > 0 ? StockMovementType.Entry : StockMovementType.Exit, delta, before, product.Stock, note, now));
        }
    }

    private static void EnsureStock(Product product, int quantity)
    {
        if (product.TrackStock && product.Stock < quantity)
            throw new CatalogValidationException($"No hay suficientes existencias de {product.Name}. Disponibles: {product.Stock}.");
    }
}
