using Microsoft.EntityFrameworkCore;
using Posnex.BLL.Catalog;
using Posnex.DAL.Persistence;
using Posnex.Entities;

namespace Posnex.DAL.Catalog;

public sealed class StockMovementRepository(PosnexDbContext dbContext) : IStockMovementRepository
{
    public Task<bool> IsBusinessOwnerAsync(Guid businessId, Guid userId, CancellationToken cancellationToken) =>
        dbContext.BusinessMemberships.AnyAsync(membership => membership.BusinessId == businessId
            && membership.UserId == userId && membership.IsActive && membership.Role == BusinessRole.Owner,
            cancellationToken);

    public Task<StockMovement?> GetByClientRequestIdAsync(
        Guid businessId, Guid clientRequestId, CancellationToken cancellationToken) =>
        dbContext.StockMovements.FirstOrDefaultAsync(movement =>
            movement.BusinessId == businessId && movement.ClientRequestId == clientRequestId,
            cancellationToken);

    public async Task<IReadOnlyList<StockMovement>> ListAsync(
        Guid businessId, Guid productId, CancellationToken cancellationToken) =>
        await dbContext.StockMovements.AsNoTracking().Where(movement => movement.BusinessId == businessId
            && movement.ProductId == productId)
            .OrderByDescending(movement => movement.CreatedAt).ToListAsync(cancellationToken);

    public Task AddAsync(StockMovement movement, CancellationToken cancellationToken) =>
        dbContext.StockMovements.AddAsync(movement, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
