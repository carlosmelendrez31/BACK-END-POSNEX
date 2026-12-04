
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Posnex.BLL.Businesses;
using Posnex.BLL.Sales;
using Posnex.DAL.Persistence;
using Posnex.Entities;

namespace Posnex.DAL.Sales;

public sealed class SaleRepository(PosnexDbContext dbContext) : ISaleRepository
{
    private const string ClientRequestUniqueIndex =
        "IX_orders_business_id_client_request_id";

    public Task<Order?> GetByClientRequestAsync(
        Guid businessId,
        Guid clientRequestId,
        CancellationToken cancellationToken) =>
        dbContext.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .Include(order => order.Payments)
            .FirstOrDefaultAsync(
                order => order.BusinessId == businessId &&
                         order.ClientRequestId == clientRequestId,
                cancellationToken);

    public async Task<Order> CreateAsync(
        Guid businessId,
        Guid userId,
        CreateSaleCommand command,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction =
                await dbContext.Database.BeginTransactionAsync(cancellationToken);

            var hasMembership = await dbContext.BusinessMemberships
                .AnyAsync(
                    membership => membership.BusinessId == businessId &&
                                  membership.UserId == userId &&
                                  membership.IsActive,
                    cancellationToken);

            if (!hasMembership)
                throw new BusinessValidationException(
                    "No tienes acceso a este negocio.");

            var isEcommerce = await dbContext.Businesses
                .AnyAsync(
                    business => business.Id == businessId &&
                                business.Type == BusinessType.Ecommerce,
                    cancellationToken);

            if (!isEcommerce)
                throw new BusinessValidationException(
                    "Este negocio no estÃ¡ habilitado para registrar ventas de comercio.");

            // Evita registrar nuevamente una solicitud ya procesada.
            var existing = await GetByClientRequestAsync(
                businessId,
                command.ClientRequestId,
                cancellationToken);

            if (existing is not null)
            {
                await transaction.CommitAsync(cancellationToken);
                return existing;
            }

            var now = DateTimeOffset.UtcNow;
            decimal subtotal = 0m;

            var products = new List<(Product Product, int Quantity)>();

            // Bloquea los productos en orden de ID para reducir deadlocks.
            foreach (var item in command.Items.OrderBy(item => item.ProductId))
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
                        "Uno de los productos no existe, estÃ¡ inactivo o no pertenece a este negocio.");

                if (product.Price < 0)
                    throw new BusinessValidationException(
                        $"El precio del producto {product.Name} no es vÃ¡lido.");

                if (product.TrackStock && product.Stock < item.Quantity)
                    throw new BusinessValidationException(
                        $"Existencias insuficientes para {product.Name}. Disponibles: {product.Stock}.");

                subtotal += product.Price * item.Quantity;

                products.Add((product, item.Quantity));
            }

            if (command.Discount > subtotal)
                throw new BusinessValidationException(
                    "El descuento no puede ser mayor que el subtotal.");

            var total = subtotal - command.Discount;

            if (total <= 0)
                throw new BusinessValidationException(
                    "El total de la venta debe ser mayor que cero.");

            var paymentTotal = command.Payments.Sum(payment => payment.Amount);

            if (paymentTotal != total)
                throw new BusinessValidationException(
                    "La suma de los pagos debe coincidir con el total de la venta.");

            var folio = $"V-{now:yyyyMMdd}-{Guid.NewGuid():N}"[..31];

            var order = new Order(
                businessId: businessId,
                clientRequestId: command.ClientRequestId,
                createdBy: userId,
                kind: "sale",
                total: total,
                customerName: command.CustomerName,
                customerPhone: command.CustomerPhone,
                origin: "online",
                now: now,
                subtotal: subtotal,
                discount: command.Discount,
                folio: folio);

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

                if (product.TrackStock)
                {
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
                        $"Venta {folio}",
                        now));
                }
            }

            foreach (var payment in command.Payments)
            {
                order.AddPayment(new OrderPayment(
                    order.Id,
                    payment.Method,
                    payment.Amount,
                    payment.Reference,
                    now));
            }

            if (order.HasBeenPaid())
                order.ChangeStatus("completed", now);

            await dbContext.Orders.AddAsync(order, cancellationToken);

            // Guarda venta, detalles, pagos, existencias y movimientos.
            await dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return order;
        }
        catch (DbUpdateException exception)
            when (IsDuplicateClientRequest(exception))
        {
            // Otra solicitud pudo registrar la misma venta primero.
            // Se limpia el seguimiento antes de consultar el registro ganador.
            dbContext.ChangeTracker.Clear();

            var existing = await GetByClientRequestAsync(
                businessId,
                command.ClientRequestId,
                cancellationToken);

            if (existing is not null)
                return existing;

            throw;
        }
    }

    public async Task<IReadOnlyList<Order>> ListAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var hasAccess = await dbContext.BusinessMemberships
            .AnyAsync(
                membership => membership.BusinessId == businessId &&
                              membership.UserId == userId &&
                              membership.IsActive,
                cancellationToken);

        if (!hasAccess)
            throw new BusinessValidationException(
                "No tienes acceso a este negocio.");

        var isEcommerce = await dbContext.Businesses
            .AnyAsync(
                business => business.Id == businessId &&
                            business.Type == BusinessType.Ecommerce,
                cancellationToken);

        if (!isEcommerce)
            throw new BusinessValidationException(
                "Este negocio no estÃ¡ habilitado para consultar ventas.");

        return await dbContext.Orders
            .AsNoTracking()
            .Include(order => order.Items)
            .Include(order => order.Payments)
            .Where(order => order.BusinessId == businessId &&
                            order.Kind == "sale")
            .OrderByDescending(order => order.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    private static bool IsDuplicateClientRequest(
        DbUpdateException exception)
    {
        return exception.InnerException is PostgresException postgresException &&
               postgresException.SqlState == PostgresErrorCodes.UniqueViolation &&
               postgresException.ConstraintName is ClientRequestUniqueIndex or "orders_business_id_client_request_id_key";
    }
}
