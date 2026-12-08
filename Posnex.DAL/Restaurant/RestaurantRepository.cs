
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Posnex.BLL.Businesses;
using Posnex.BLL.Catalog;
using Posnex.BLL.Restaurant;
using Posnex.DAL.Persistence;
using Posnex.Entities;

namespace Posnex.DAL.Restaurant;

public sealed class RestaurantRepository(
    PosnexDbContext dbContext) : IRestaurantRepository
{
    private const string ClientRequestUniqueIndex =
        "IX_orders_business_id_client_request_id";

    public Task EnsureManagerAccessAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken) =>
        ValidateRestaurantAccessAsync(businessId, userId, cancellationToken);

    public Task<RestaurantWaiter?> FindWaiterAsync(
        Guid businessId,
        Guid waiterId,
        CancellationToken cancellationToken) =>
        dbContext.RestaurantWaiters.AsNoTracking()
            .FirstOrDefaultAsync(waiter => waiter.Id == waiterId && waiter.BusinessId == businessId, cancellationToken);

    public async Task<WaiterSession?> GetWaiterSessionAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var row = await (
            from waiter in dbContext.RestaurantWaiters.AsNoTracking()
            join business in dbContext.Businesses.AsNoTracking() on waiter.BusinessId equals business.Id
            where waiter.UserId == userId && waiter.IsActive && business.Type == BusinessType.Restaurant
            select new
            {
                waiter.Id,
                BusinessId = business.Id,
                waiter.Name,
                BusinessName = business.Name,
                waiter.Username,
                business.WaitersCanCharge,
                business.AcceptsTransfers,
                business.TransferAccount
            })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : new WaiterSession(row.Id, row.BusinessId, row.Name, row.BusinessName, row.Username,
                row.WaitersCanCharge, row.AcceptsTransfers ? row.TransferAccount : null);
    }

    public async Task<RestaurantSettings> GetSettingsAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await ValidateRestaurantAccessAsync(businessId, userId, cancellationToken);
        var canCharge = await dbContext.Businesses.AsNoTracking()
            .Where(business => business.Id == businessId)
            .Select(business => business.WaitersCanCharge)
            .FirstAsync(cancellationToken);
        return new RestaurantSettings(canCharge);
    }

    public async Task<RestaurantSettings> UpdateSettingsAsync(
        Guid businessId,
        Guid userId,
        RestaurantSettings settings,
        CancellationToken cancellationToken)
    {
        await EnsureManagerAccessAsync(businessId, userId, cancellationToken);
        var business = await dbContext.Businesses
            .FirstAsync(item => item.Id == businessId, cancellationToken);
        business.SetWaitersCanCharge(settings.WaitersCanCharge, DateTimeOffset.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);
        return new RestaurantSettings(business.WaitersCanCharge);
    }

    public async Task<IReadOnlyList<RestaurantOrderResponse>> GetWaiterOrdersAsync(
        Guid businessId,
        Guid waiterId,
        DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        var orders = await dbContext.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .Include(order => order.Payments)
            .Where(order =>
                order.BusinessId == businessId &&
                order.Kind == "restaurant" &&
                order.WaiterId == waiterId &&
                (order.CreatedAt >= since ||
                 (order.Status != "completed" && order.Status != "cancelled")))
            .OrderByDescending(order => order.CreatedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        return orders.Select(ToOrderResponse).ToList();
    }

    public async Task<IReadOnlyList<RestaurantMenuItemResponse>> GetMenuAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await ValidateRestaurantAccessAsync(
            businessId, userId, cancellationToken, allowWaiter: true);

        return await (
            from product in dbContext.Products.AsNoTracking()
            join category in dbContext.Categories.AsNoTracking()
                on product.CategoryId equals category.Id
            where product.BusinessId == businessId &&
                  product.IsActive &&
                  !product.IsDeleted
            orderby category.Name, product.Name
            select new RestaurantMenuItemResponse(
                product.Id,
                product.BusinessId,
                product.CategoryId,
                category.Name,
                product.Name,
                product.Price,
                product.Stock,
                product.TrackStock,
                product.IsActive,
                product.ImageUrl
            )
        ).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WaiterResponse>> GetWaitersAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await ValidateRestaurantAccessAsync(
            businessId, userId, cancellationToken);

        var waiters = await dbContext.RestaurantWaiters
            .AsNoTracking()
            .Where(waiter => waiter.BusinessId == businessId)
            .OrderBy(waiter => waiter.Name)
            .ToListAsync(cancellationToken);

        return waiters
            .Select(ToWaiterResponse)
            .ToList();
    }

    public async Task<WaiterResponse> CreateWaiterAsync(
        Guid businessId,
        Guid userId,
        CreateWaiterCommand command,
        Guid? accountUserId,
        CancellationToken cancellationToken)
    {
        await ValidateRestaurantAccessAsync(
            businessId, userId, cancellationToken);

        var now = DateTimeOffset.UtcNow;

        var waiter = new RestaurantWaiter(
            businessId,
            command.Name,
            command.Phone,
            now);
        if (accountUserId is { } account)
            waiter.LinkAccount(account, command.Username!, now);

        await dbContext.RestaurantWaiters.AddAsync(
            waiter, cancellationToken);

        await dbContext.SaveChangesAsync(cancellationToken);

        return ToWaiterResponse(waiter);
    }

    public async Task<WaiterResponse> UpdateWaiterAsync(
        Guid businessId,
        Guid userId,
        Guid waiterId,
        UpdateWaiterCommand command,
        Guid? newAccountUserId,
        CancellationToken cancellationToken)
    {
        await ValidateRestaurantAccessAsync(
            businessId, userId, cancellationToken);

        var waiter = await dbContext.RestaurantWaiters
            .FirstOrDefaultAsync(
                item => item.Id == waiterId &&
                        item.BusinessId == businessId,
                cancellationToken);

        if (waiter is null)
            throw new BusinessValidationException(
                "El mesero no existe en este negocio.");

        var now = DateTimeOffset.UtcNow;

        waiter.Update(command.Name, command.Phone, now);
        waiter.SetActive(command.IsActive, now);
        if (newAccountUserId is { } account)
            waiter.LinkAccount(account, command.Username!, now);
        else if (waiter.UserId is not null && command.Username is { } username && username != waiter.Username)
            waiter.Rename(username, now);

        await dbContext.SaveChangesAsync(cancellationToken);

        return ToWaiterResponse(waiter);
    }

    public async Task DeleteWaiterAsync(
        Guid businessId,
        Guid userId,
        Guid waiterId,
        CancellationToken cancellationToken)
    {
        await ValidateRestaurantAccessAsync(
            businessId, userId, cancellationToken);

        var waiter = await dbContext.RestaurantWaiters
            .FirstOrDefaultAsync(
                item => item.Id == waiterId &&
                        item.BusinessId == businessId,
                cancellationToken);

        if (waiter is null)
            throw new BusinessValidationException(
                "El mesero no existe en este negocio.");

        waiter.SetActive(false, DateTimeOffset.UtcNow);

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RestaurantOrderResponse>> GetOrdersAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await ValidateRestaurantAccessAsync(
            businessId, userId, cancellationToken);

        var orders = await dbContext.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .Include(order => order.Payments)
            .Where(order =>
                order.BusinessId == businessId &&
                order.Kind == "restaurant")
            .OrderByDescending(order => order.CreatedAt)
            .ToListAsync(cancellationToken);

        return orders
            .Select(ToOrderResponse)
            .ToList();
    }

    public async Task<RestaurantOrderResponse> CreateOrderAsync(
        Guid businessId,
        Guid userId,
        CreateRestaurantOrderCommand command,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction =
                await dbContext.Database.BeginTransactionAsync(
                    cancellationToken);

            await ValidateRestaurantAccessAsync(
                businessId, userId, cancellationToken, allowWaiter: true);

            var existing = await GetOrderByClientRequestAsync(
                businessId,
                command.ClientRequestId,
                cancellationToken);

            if (existing is not null)
            {
                if (existing.Kind != "restaurant")
                    throw new BusinessValidationException(
                        "El identificador de solicitud ya fue utilizado por otro tipo de pedido.");

                await transaction.CommitAsync(cancellationToken);

                return ToOrderResponse(existing);
            }

            var waiter = await dbContext.RestaurantWaiters
                .FirstOrDefaultAsync(
                    item => item.Id == command.WaiterId &&
                            item.BusinessId == businessId &&
                            item.IsActive,
                    cancellationToken);

            if (waiter is null)
                throw new BusinessValidationException(
                    "El mesero seleccionado no existe o está inactivo.");

            var now = DateTimeOffset.UtcNow;
            decimal subtotal = 0m;

            var products = new List<(Product Product, int Quantity)>();

            foreach (var item in command.Items.OrderBy(
                         item => item.ProductId))
            {
                var product = await dbContext.Products
                    .FromSqlInterpolated(
                        $"""
                        SELECT *
                        FROM products
                        WHERE id = {item.ProductId}
                          AND business_id = {businessId}
                          AND is_active = TRUE
                          AND is_deleted = FALSE
                        FOR UPDATE
                        """)
                    .SingleOrDefaultAsync(cancellationToken);

                if (product is null)
                    throw new BusinessValidationException(
                        "Uno de los productos no existe, está inactivo o no pertenece a este negocio.");

                if (product.Price < 0)
                    throw new BusinessValidationException(
                        $"El precio de {product.Name} no es válido.");

                if (product.TrackStock &&
                    product.Stock < item.Quantity)
                    throw new BusinessValidationException(
                        $"Existencias insuficientes para {product.Name}. Disponibles: {product.Stock}.");

                subtotal += product.Price * item.Quantity;

                products.Add((product, item.Quantity));
            }

            if (command.Discount > subtotal)
                throw new BusinessValidationException(
                    "El descuento no puede superar el subtotal.");

            var total = subtotal - command.Discount;

            if (total <= 0)
                throw new BusinessValidationException(
                    "El total de la comanda debe ser mayor que cero.");

            var folio = $"R-{now:yyyyMMdd}-{Guid.NewGuid():N}"[..31];

            var order = new Order(
                businessId: businessId,
                clientRequestId: command.ClientRequestId,
                createdBy: userId,
                kind: "restaurant",
                total: total,
                customerName: null,
                customerPhone: null,
                origin: "offline",
                now: now,
                subtotal: subtotal,
                discount: command.Discount,
                folio: folio,
                tableName: command.TableName,
                waiterId: waiter.Id,
                waiterName: waiter.Name,
                kitchenNote: command.KitchenNote);

            foreach (var entry in products)
            {
                var product = entry.Product;
                var quantity = entry.Quantity;

                order.Items.Add(new OrderItem(
                    order.Id,
                    product.Id,
                    product.Name,
                    quantity,
                    product.Price));

                if (!product.TrackStock)
                    continue;

                var stockBefore = product.Stock;

                product.DecreaseStock(quantity, now);

                dbContext.StockMovements.Add(new StockMovement(
                    Guid.NewGuid(),
                        businessId,
                    product.Id,
                    userId,
                    StockMovementType.Exit,
                    -quantity,
                    stockBefore,
                    product.Stock,
                    $"Comanda {folio}",
                    now));
            }

            await dbContext.Orders.AddAsync(
                order, cancellationToken);

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return ToOrderResponse(order);
        }
        catch (DbUpdateException exception)
            when (IsDuplicateClientRequest(exception))
        {
            dbContext.ChangeTracker.Clear();

            var existing = await GetOrderByClientRequestAsync(
                businessId,
                command.ClientRequestId,
                cancellationToken);

            if (existing is not null &&
                existing.Kind == "restaurant")
                return ToOrderResponse(existing);

            throw;
        }
    }

    public async Task<RestaurantOrderResponse> ChangeOrderStatusAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        string status,
        Guid? waiterId,
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        await ValidateRestaurantAccessAsync(
            businessId, userId, cancellationToken, allowWaiter: waiterId is not null);

        await dbContext.Database.SqlQuery<int>($"""
            SELECT 1 AS "Value" FROM orders
            WHERE id = {orderId} AND business_id = {businessId} AND kind = 'restaurant'
            FOR UPDATE
            """).ToListAsync(cancellationToken);

        var order = await dbContext.Orders
            .Include(item => item.Items)
            .Include(item => item.Payments)
            .FirstOrDefaultAsync(
                item => item.Id == orderId &&
                        item.BusinessId == businessId &&
                        item.Kind == "restaurant",
                cancellationToken);

        if (order is null)
            throw new BusinessValidationException(
                "La comanda no existe.");

        if (waiterId is not null && order.WaiterId != waiterId)
            throw new BusinessValidationException(
                "Esta comanda la tomó otro mesero.");

        // El mesero entrega lo que ya salió o cancela lo que todavía no se sirve.
        var allowed = waiterId is not null
            ? (order.Status, status) is
                ("pending" or "preparing" or "ready", "delivered") or
                ("pending" or "preparing", "cancelled")
            : (order.Status, status) switch
        {
            ("pending", "preparing") => true,
            ("pending", "cancelled") => true,
            ("preparing", "ready") => true,
            ("preparing", "cancelled") => true,
            ("ready", "delivered") => true,
            ("ready", "cancelled") => true,
            _ => false
        };

        if (!allowed)
            throw new BusinessValidationException(
                $"No se puede cambiar la comanda de '{order.Status}' a '{status}'.");

        var now = DateTimeOffset.UtcNow;

        if (status == "cancelled")
        {
            foreach (var item in order.Items.OrderBy(
                         item => item.ProductId))
            {
                var product = await dbContext.Products
                    .FromSqlInterpolated(
                        $"""
                        SELECT *
                        FROM products
                        WHERE id = {item.ProductId}
                          AND business_id = {businessId}
                          AND is_deleted = FALSE
                        FOR UPDATE
                        """)
                    .SingleOrDefaultAsync(cancellationToken);

                if (product is null)
                    throw new BusinessValidationException(
                        $"No se encontró el producto {item.ProductName} para devolver sus existencias.");

                if (!product.TrackStock)
                    continue;

                var stockBefore = product.Stock;
                var stockAfter = checked(stockBefore + item.Quantity);

                await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    UPDATE products
                    SET stock = {stockAfter},
                        updated_at = {now}
                    WHERE id = {product.Id}
                      AND business_id = {businessId}
                    """,
                    cancellationToken);

                dbContext.StockMovements.Add(new StockMovement(
                    Guid.NewGuid(),
                    businessId,
                    product.Id,
                    userId,
                    StockMovementType.Entry,
                    item.Quantity,
                    stockBefore,
                    stockAfter,
                    $"Cancelación de comanda {order.Folio}",
                    now));
            }
        }

        order.ChangeStatus(status, now);

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToOrderResponse(order);
    }

    public async Task<RestaurantOrderResponse> UpdateOrderAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        UpdateRestaurantOrderCommand command,
        Guid? waiterId,
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        await ValidateRestaurantAccessAsync(
            businessId, userId, cancellationToken, allowWaiter: waiterId is not null);

        await dbContext.Database.SqlQuery<int>($"""
            SELECT 1 AS "Value" FROM orders
            WHERE id = {orderId} AND business_id = {businessId} AND kind = 'restaurant'
            FOR UPDATE
            """).ToListAsync(cancellationToken);

        var order = await dbContext.Orders
            .Include(item => item.Items)
            .Include(item => item.Payments)
            .FirstOrDefaultAsync(
                item => item.Id == orderId &&
                        item.BusinessId == businessId &&
                        item.Kind == "restaurant",
                cancellationToken)
            ?? throw new PosnexResourceNotFoundException("La comanda no existe.");

        if (waiterId is not null && order.WaiterId != waiterId)
            throw new BusinessValidationException("Esta comanda la tomó otro mesero.");

        if (order.Status is not ("pending" or "preparing" or "ready"))
            throw new BusinessValidationException(
                "Esta comanda ya se entregó o se canceló; ya no se puede cambiar.");

        var now = DateTimeOffset.UtcNow;
        var desired = command.Items.ToDictionary(item => item.ProductId, item => item.Quantity);
        var addsFood = false;

        foreach (var productId in desired.Keys.Union(order.Items.Select(item => item.ProductId)).Order())
        {
            var line = order.Items.FirstOrDefault(item => item.ProductId == productId);
            var before = line?.Quantity ?? 0;
            var after = desired.GetValueOrDefault(productId);
            var delta = after - before;
            if (delta == 0) continue;

            if (delta < 0 && order.Status != "pending")
                throw new BusinessValidationException(
                    $"{line!.ProductName} ya está en cocina; solo puedes agregar, no quitar.");

            var product = await dbContext.Products
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM products
                    WHERE id = {productId}
                      AND business_id = {businessId}
                      AND is_deleted = FALSE
                    FOR UPDATE
                    """)
                .SingleOrDefaultAsync(cancellationToken);

            if (product is null || (delta > 0 && !product.IsActive))
                throw new BusinessValidationException(
                    "Uno de los productos no existe, está inactivo o no pertenece a este negocio.");

            if (delta > 0 && product.TrackStock && product.Stock < delta)
                throw new BusinessValidationException(
                    $"Existencias insuficientes para {product.Name}. Disponibles: {product.Stock}.");

            if (product.TrackStock)
            {
                var stockBefore = product.ApplyStockDelta(-delta, now);
                dbContext.StockMovements.Add(new StockMovement(
                    Guid.NewGuid(),
                    businessId,
                    product.Id,
                    userId,
                    delta > 0 ? StockMovementType.Exit : StockMovementType.Entry,
                    -delta,
                    stockBefore,
                    product.Stock,
                    $"Cambio en comanda {order.Folio}",
                    now));
            }

            if (line is null)
            {
                var item = new OrderItem(order.Id, product.Id, product.Name, after, product.Price);
                order.Items.Add(item);
                dbContext.Add(item);
            }
            else if (after == 0)
            {
                order.Items.Remove(line);
                dbContext.Remove(line);
            }
            else
            {
                line.ChangeQuantity(after);
            }

            addsFood |= delta > 0;
        }

        if (order.Items.Count == 0)
            throw new BusinessValidationException("Agrega al menos un producto a la comanda.");

        order.UpdateRestaurantDetails(
            command.TableName,
            order.WaiterId ?? throw new BusinessValidationException("La comanda no tiene mesero."),
            order.WaiterName ?? string.Empty,
            command.KitchenNote,
            now);
        try
        {
            order.RecalculateRestaurantTotals(now);
        }
        catch (InvalidOperationException exception)
        {
            throw new BusinessValidationException(exception.Message);
        }

        // Si ya estaba lista y le agregan platillos, vuelve a cocina.
        if (addsFood && order.Status == "ready")
            order.ChangeStatus("preparing", now);

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToOrderResponse(order);
    }

    public async Task<RestaurantOrderResponse> CheckoutAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        CheckoutRestaurantOrderCommand command,
        Guid? waiterId,
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        await ValidateRestaurantAccessAsync(
            businessId, userId, cancellationToken, allowWaiter: waiterId is not null);

        if (waiterId is not null &&
            !await dbContext.Businesses.AnyAsync(
                business => business.Id == businessId && business.WaitersCanCharge,
                cancellationToken))
            throw new BusinessValidationException(
                "En este restaurante se cobra en caja.");

        await dbContext.Database.SqlQuery<int>($"""
            SELECT 1 AS "Value" FROM orders
            WHERE id = {orderId} AND business_id = {businessId} AND kind = 'restaurant'
            FOR UPDATE
            """).ToListAsync(cancellationToken);

        var order = await dbContext.Orders
            .Include(item => item.Items)
            .Include(item => item.Payments)
            .FirstOrDefaultAsync(
                item => item.Id == orderId &&
                        item.BusinessId == businessId &&
                        item.Kind == "restaurant",
                cancellationToken);

        if (order is null)
            throw new BusinessValidationException(
                "La comanda no existe.");

        if (waiterId is not null && order.WaiterId != waiterId)
            throw new BusinessValidationException(
                "Esta comanda la tomó otro mesero.");

        if (order.Status != "delivered")
            throw new BusinessValidationException(
                "La comanda debe estar entregada antes de cobrarla.");

        if (order.HasBeenPaid() || order.Payments.Count > 0)
            throw new BusinessValidationException(
                "La comanda ya tiene pagos registrados.");

        // El mesero cobra la comanda completa en un solo pago.
        if (waiterId is not null)
            command = new CheckoutRestaurantOrderCommand(
                [command.Payments[0] with { Amount = order.Total }]);

        var paymentTotal = command.Payments.Sum(
            payment => payment.Amount);

        if (paymentTotal != order.Total)
            throw new BusinessValidationException(
                "La suma de los pagos debe coincidir exactamente con el total de la comanda.");

        var now = DateTimeOffset.UtcNow;

        foreach (var payment in command.Payments)
        {
            var orderPayment = new OrderPayment(
                order.Id, payment.Method, payment.Amount, payment.Reference, now, waiterId);
            order.AddPayment(orderPayment);
            dbContext.OrderPayments.Add(orderPayment);
        }

        if (!order.HasBeenPaid())
            throw new BusinessValidationException(
                "No se pudo completar el pago de la comanda.");

        order.ChangeStatus("completed", now);

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToOrderResponse(order);
    }

    /// <param name="allowWaiter">Un mesero activo del negocio también entra (menú y comandas).</param>
    private async Task ValidateRestaurantAccessAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken,
        bool allowWaiter = false)
    {
        var hasMembership = await dbContext.BusinessMemberships
            .AnyAsync(
                membership =>
                    membership.BusinessId == businessId &&
                    membership.UserId == userId &&
                    membership.IsActive,
                cancellationToken)
            || (allowWaiter && await dbContext.RestaurantWaiters
                .AnyAsync(
                    waiter =>
                        waiter.BusinessId == businessId &&
                        waiter.UserId == userId &&
                        waiter.IsActive,
                    cancellationToken));

        if (!hasMembership)
            throw new BusinessValidationException(
                "No tienes acceso a este negocio.");

        var isRestaurant = await dbContext.Businesses
            .AnyAsync(
                business =>
                    business.Id == businessId &&
                    business.Type == BusinessType.Restaurant,
                cancellationToken);

        if (!isRestaurant)
            throw new BusinessValidationException(
                "Este negocio no está habilitado para operaciones de restaurante.");
    }

    private Task<Order?> GetOrderByClientRequestAsync(
        Guid businessId,
        Guid clientRequestId,
        CancellationToken cancellationToken)
    {
        return dbContext.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .Include(order => order.Payments)
            .FirstOrDefaultAsync(
                order => order.BusinessId == businessId &&
                         order.ClientRequestId == clientRequestId,
                cancellationToken);
    }

    private static WaiterResponse ToWaiterResponse(
        RestaurantWaiter waiter)
    {
        return new WaiterResponse(
            waiter.Id,
            waiter.BusinessId,
            waiter.Name,
            waiter.Phone,
            waiter.IsActive,
            waiter.CreatedAt,
            waiter.UpdatedAt,
            waiter.Username);
    }

    private static RestaurantOrderResponse ToOrderResponse(
        Order order)
    {
        return new RestaurantOrderResponse(
            order.Id,
            order.BusinessId,
            order.ClientRequestId,
            order.Folio,
            order.TableName ?? string.Empty,
            order.WaiterId,
            order.WaiterName,
            order.KitchenNote,
            order.Status,
            order.Subtotal,
            order.Discount,
            order.Total,
            order.CreatedAt,
            order.Items.Select(item =>
                new RestaurantOrderItemResponse(
                    item.ProductId,
                    item.ProductName,
                    item.Quantity,
                    item.UnitPrice,
                    item.LineTotal))
                .ToList(),
            order.Payments.Select(payment =>
                new RestaurantPaymentResponse(
                    payment.Method,
                    payment.Amount,
                    payment.Reference,
                    payment.CollectedByWaiterId is not null))
                .ToList());
    }

    private static bool IsDuplicateClientRequest(
        DbUpdateException exception)
    {
        return exception.InnerException is PostgresException postgres &&
               postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
               postgres.ConstraintName is ClientRequestUniqueIndex or "orders_business_id_client_request_id_key";
    }
}
