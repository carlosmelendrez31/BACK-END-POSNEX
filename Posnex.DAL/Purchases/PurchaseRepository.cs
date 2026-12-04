using Microsoft.EntityFrameworkCore;
using Npgsql;
using Posnex.BLL.Catalog;
using Posnex.BLL.Purchases;
using Posnex.DAL.Persistence;
using Posnex.Entities;

namespace Posnex.DAL.Purchases;

public sealed class PurchaseRepository(PosnexDbContext dbContext) : IPurchaseRepository
{
    private const int HistoryLimit = 200;

    public Task<bool> IsBusinessOwnerAsync(Guid businessId, Guid userId, CancellationToken cancellationToken) =>
        dbContext.BusinessMemberships.AnyAsync(membership => membership.BusinessId == businessId
            && membership.UserId == userId && membership.IsActive && membership.Role == BusinessRole.Owner,
            cancellationToken);

    public async Task<IReadOnlyList<Purchase>> ListAsync(Guid businessId, CancellationToken cancellationToken) =>
        await dbContext.Purchases.AsNoTracking().Include(purchase => purchase.Items)
            .Where(purchase => purchase.BusinessId == businessId)
            .OrderByDescending(purchase => purchase.CreatedAt).ThenBy(purchase => purchase.Id)
            .Take(HistoryLimit).ToListAsync(cancellationToken);

    public Task<Purchase?> GetAsync(Guid businessId, Guid purchaseId, CancellationToken cancellationToken) =>
        dbContext.Purchases.Include(purchase => purchase.Items).FirstOrDefaultAsync(
            purchase => purchase.BusinessId == businessId && purchase.Id == purchaseId, cancellationToken);

    public Task<Purchase?> GetByClientRequestIdAsync(
        Guid businessId, Guid clientRequestId, CancellationToken cancellationToken) =>
        dbContext.Purchases.AsNoTracking().Include(purchase => purchase.Items).FirstOrDefaultAsync(
            purchase => purchase.BusinessId == businessId && purchase.ClientRequestId == clientRequestId,
            cancellationToken);

    public async Task<Purchase> CreateAsync(
        Guid businessId, Guid userId, CreatePurchaseCommand command, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            var now = DateTimeOffset.UtcNow;
            var folio = $"C-{now:yyyyMMdd}-{Guid.NewGuid():N}"[..31];
            var purchase = new Purchase(businessId, command.ClientRequestId, userId, folio,
                command.SupplierName, command.Note, now);

            // Se bloquean en orden de ID, igual que en las ventas, para evitar bloqueos cruzados.
            foreach (var item in command.Items.OrderBy(item => item.ProductId))
            {
                var product = await LockProductAsync(businessId, item.ProductId, cancellationToken);
                if (product is null || product.IsDeleted)
                    throw new CatalogValidationException("Uno de los productos no existe o no pertenece a este negocio.");
                purchase.AddItem(product, item.Quantity, item.UnitCost);
                if (product.TrackStock)
                    ApplyStock(product, userId, item.Quantity, $"Compra {folio}", now);
                product.UpdateCost(item.UnitCost, now);
            }

            await dbContext.Purchases.AddAsync(purchase, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return purchase;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_purchases_business_id_client_request_id"
        })
        {
            // Otra solicitud idéntica se registró primero: se devuelve esa compra.
            dbContext.ChangeTracker.Clear();
            return await GetByClientRequestIdAsync(businessId, command.ClientRequestId, cancellationToken)
                ?? throw new InvalidOperationException("No se encontró la compra registrada.", exception);
        }
    }

    public async Task<Purchase?> UpdateAsync(
        Guid businessId, Guid purchaseId, UpdatePurchaseCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var purchase = await LockPurchaseAsync(businessId, purchaseId, cancellationToken);
        if (purchase is null) return null;
        if (purchase.Status == PurchaseStatus.Cancelled)
            throw new CatalogValidationException("No puedes editar una compra cancelada.");
        purchase.UpdateDetails(command.SupplierName, command.Note, DateTimeOffset.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return purchase;
    }

    public async Task<Purchase?> CancelAsync(
        Guid businessId, Guid purchaseId, Guid userId, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var purchase = await LockPurchaseAsync(businessId, purchaseId, cancellationToken);
        if (purchase is null || purchase.Status == PurchaseStatus.Cancelled) return purchase;

        var now = DateTimeOffset.UtcNow;
        foreach (var item in purchase.Items.Where(item => item.StockApplied).OrderBy(item => item.ProductId))
        {
            var product = await LockProductAsync(businessId, item.ProductId, cancellationToken)
                ?? throw new InvalidOperationException("No se encontró un producto de la compra.");
            if (product.Stock < item.Quantity)
                throw new CatalogValidationException(
                    $"No puedes cancelar la compra: ya se usaron existencias de {item.ProductName}. Disponibles: {product.Stock}.");
            ApplyStock(product, userId, -item.Quantity, $"Cancelación de compra {purchase.Folio}", now);
        }
        purchase.Cancel(now);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return purchase;
    }

    private async Task<Purchase?> LockPurchaseAsync(Guid businessId, Guid purchaseId, CancellationToken cancellationToken)
    {
        var purchase = await dbContext.Purchases
            .FromSqlInterpolated($"SELECT * FROM purchases WHERE id = {purchaseId} AND business_id = {businessId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
        if (purchase is not null)
            await dbContext.Entry(purchase).Collection(value => value.Items).LoadAsync(cancellationToken);
        return purchase;
    }

    private Task<Product?> LockProductAsync(Guid businessId, Guid productId, CancellationToken cancellationToken) =>
        dbContext.Products
            .FromSqlInterpolated($"SELECT * FROM products WHERE id = {productId} AND business_id = {businessId} FOR UPDATE")
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(cancellationToken);

    private void ApplyStock(Product product, Guid userId, int delta, string note, DateTimeOffset now)
    {
        int before;
        try
        {
            before = product.ApplyStockDelta(delta, now);
        }
        catch (OverflowException)
        {
            throw new CatalogValidationException($"Las existencias de {product.Name} exceden el límite permitido.");
        }
        dbContext.StockMovements.Add(new StockMovement(Guid.NewGuid(), product.BusinessId, product.Id, userId,
            delta > 0 ? StockMovementType.Entry : StockMovementType.Exit, delta, before, product.Stock, note, now));
    }
}
