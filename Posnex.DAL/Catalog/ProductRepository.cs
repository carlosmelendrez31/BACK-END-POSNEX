using Microsoft.EntityFrameworkCore;
using Posnex.BLL.Catalog;
using Posnex.DAL.Persistence;
using Posnex.Entities;

namespace Posnex.DAL.Catalog;

public sealed class ProductRepository(PosnexDbContext dbContext) : IProductRepository
{
    public Task<bool> IsBusinessOwnerAsync(Guid businessId, Guid userId, CancellationToken cancellationToken) =>
        dbContext.BusinessMemberships.AnyAsync(membership => membership.BusinessId == businessId
            && membership.UserId == userId && membership.IsActive && membership.Role == BusinessRole.Owner,
            cancellationToken);

    public Task<bool> CategoryExistsAsync(Guid businessId, Guid categoryId, CancellationToken cancellationToken) =>
        dbContext.Categories.AnyAsync(category => category.BusinessId == businessId && category.Id == categoryId,
            cancellationToken);

    public Task<Product?> GetByClientRequestIdAsync(
        Guid businessId, Guid clientRequestId, CancellationToken cancellationToken) =>
        dbContext.Products.IgnoreQueryFilters().Include(product => product.Category).FirstOrDefaultAsync(
            product => product.BusinessId == businessId && product.ClientRequestId == clientRequestId,
            cancellationToken);

    public async Task<IReadOnlyList<Product>> ListAsync(
        Guid businessId, string? search, Guid? categoryId, CancellationToken cancellationToken)
    {
        var products = dbContext.Products.AsNoTracking().Include(product => product.Category)
            .Where(product => product.BusinessId == businessId);
        if (categoryId is not null)
            products = products.Where(product => product.CategoryId == categoryId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            products = products.Where(product => EF.Functions.ILike(product.Name, pattern)
                || EF.Functions.ILike(product.Brand, pattern)
                || EF.Functions.ILike(product.Sku, pattern)
                || (product.Barcode != null && EF.Functions.ILike(product.Barcode, pattern)));
        }
        return await products.OrderBy(product => product.Name).ToListAsync(cancellationToken);
    }

    public Task<Product?> GetAsync(Guid businessId, Guid productId, CancellationToken cancellationToken) =>
        dbContext.Products.Include(product => product.Category).FirstOrDefaultAsync(
            product => product.BusinessId == businessId && product.Id == productId, cancellationToken);

    public Task<bool> SkuExistsAsync(Guid businessId, string sku, Guid? excludingId, CancellationToken cancellationToken) =>
        dbContext.Products.AnyAsync(product => product.BusinessId == businessId && product.Id != excludingId
            && product.Sku.ToUpper() == sku.ToUpper(), cancellationToken);

    public Task<bool> BarcodeExistsAsync(
        Guid businessId, string barcode, Guid? excludingId, CancellationToken cancellationToken) =>
        dbContext.Products.AnyAsync(product => product.BusinessId == businessId && product.Id != excludingId
            && product.Barcode == barcode, cancellationToken);

    public Task AddAsync(Product product, CancellationToken cancellationToken) =>
        dbContext.Products.AddAsync(product, cancellationToken).AsTask();

    public Task SaveChangesAsync(CancellationToken cancellationToken) => dbContext.SaveChangesAsync(cancellationToken);
}
