using Microsoft.EntityFrameworkCore;
using Posnex.BLL.Catalog;
using Posnex.DAL.Persistence;
using Posnex.Entities;

namespace Posnex.DAL.Catalog;

public sealed class CategoryRepository(PosnexDbContext dbContext) : ICategoryRepository
{
    public Task<bool> IsBusinessOwnerAsync(Guid businessId, Guid userId, CancellationToken cancellationToken) =>
        dbContext.BusinessMemberships.AnyAsync(membership => membership.BusinessId == businessId
            && membership.UserId == userId && membership.IsActive && membership.Role == BusinessRole.Owner,
            cancellationToken);

    public async Task<IReadOnlyList<Category>> ListAsync(Guid businessId, CancellationToken cancellationToken) =>
        await dbContext.Categories.AsNoTracking().Where(category => category.BusinessId == businessId)
            .OrderBy(category => category.Name).ToListAsync(cancellationToken);

    public Task<Category?> GetAsync(Guid businessId, Guid categoryId, CancellationToken cancellationToken) =>
        dbContext.Categories.FirstOrDefaultAsync(category => category.BusinessId == businessId && category.Id == categoryId,
            cancellationToken);

    public Task<bool> NameExistsAsync(Guid businessId, string name, Guid? excludingId, CancellationToken cancellationToken) =>
        dbContext.Categories.AnyAsync(category => category.BusinessId == businessId
            && category.Id != excludingId && category.Name.ToUpper() == name.ToUpper(), cancellationToken);

    public Task<bool> HasProductsAsync(Guid businessId, Guid categoryId, CancellationToken cancellationToken) =>
        dbContext.Products.AnyAsync(product => product.BusinessId == businessId && product.CategoryId == categoryId,
            cancellationToken);

    public Task AddAsync(Category category, CancellationToken cancellationToken) =>
        dbContext.Categories.AddAsync(category, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
