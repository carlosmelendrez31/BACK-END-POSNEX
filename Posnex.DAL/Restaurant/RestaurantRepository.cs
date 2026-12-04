
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Posnex.BLL.Businesses;
using Posnex.BLL.Restaurant;
using Posnex.DAL.Persistence;
using Posnex.Entities;

namespace Posnex.DAL.Restaurant;

public sealed class RestaurantRepository(
    PosnexDbContext dbContext) : IRestaurantRepository
{
    private const string ClientRequestUniqueIndex =
        "IX_orders_business_id_client_request_id";

    public async Task<IReadOnlyList<RestaurantMenuItemResponse>> GetMenuAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await ValidateRestaurantAccessAsync(
            businessId, userId, cancellationToken);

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
                businessId, userId, cancellationToken);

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
                    "El mesero seleccionado no existe o estÃƒÂ¡ inactivo.");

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
                        "Uno de los productos no existe, estÃƒÂ¡ inactivo o no pertenece a este negocio.");

                if (product.Price < 0)
                    throw new BusinessValidationException(
                        $"El precio de {product.Name} no es vÃƒÂ¡lido.");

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
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        await ValidateRestaurantAccessAsync(
            businessId, userId, cancellationToken);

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

        var allowed = (order.Status, status) switch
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
                        $"No se encontrÃƒÂ³ el producto {item.ProductName} para devolver sus existencias.");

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
                    $"CancelaciÃƒÂ³n de comanda {order.Folio}",
                    now));
            }
        }

        order.ChangeStatus(status, now);

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToOrderResponse(order);
    }

    public async Task<RestaurantOrderResponse> CheckoutAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        CheckoutRestaurantOrderCommand command,
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await dbContext.Database.BeginTransactionAsync(
                cancellationToken);

        await ValidateRestaurantAccessAsync(
            businessId, userId, cancellationToken);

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

        if (order.Status != "delivered")
            throw new BusinessValidationException(
                "La comanda debe estar entregada antes de cobrarla.");

        if (order.HasBeenPaid() || order.Payments.Count > 0)
            throw new BusinessValidationException(
                "La comanda ya tiene pagos registrados.");

        var paymentTotal = command.Payments.Sum(
            payment => payment.Amount);

        if (paymentTotal != order.Total)
            throw new BusinessValidationException(
                "La suma de los pagos debe coincidir exactamente con el total de la comanda.");

        var now = DateTimeOffset.UtcNow;

        foreach (var payment in command.Payments)
        {
            var orderPayment = new OrderPayment(
                order.Id, payment.Method, payment.Amount, payment.Reference, now);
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

    private async Task ValidateRestaurantAccessAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var hasMembership = await dbContext.BusinessMemberships
            .AnyAsync(
                membership =>
                    membership.BusinessId == businessId &&
                    membership.UserId == userId &&
                    membership.IsActive,
                cancellationToken);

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
                "Este negocio no estÃƒÂ¡ habilitado para operaciones de restaurante.");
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
            waiter.UpdatedAt);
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
                    payment.Reference))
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
