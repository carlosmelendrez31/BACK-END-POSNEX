using Posnex.Entities;

namespace Posnex.BLL.Catalog;

public sealed record CategoryCommand(string Name, string? Description);
public sealed record ProductCommand(
    Guid CategoryId, string Name, string Brand, string Sku, string? Barcode,
    decimal Cost, decimal Price, int MinimumStock, string? ImageUrl,
    bool? TrackStock = null, bool? IsActive = null, int? Stock = null);
public sealed record CreateProductCommand(ProductCommand Product, int InitialStock, Guid? ClientRequestId = null);
public sealed record StockMovementCommand(
    StockMovementType Type, int Quantity, string? Note, Guid? ClientRequestId = null);

public interface ICategoryRepository
{
    Task<bool> IsBusinessOwnerAsync(Guid businessId, Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Category>> ListAsync(Guid businessId, CancellationToken cancellationToken);
    Task<Category?> GetAsync(Guid businessId, Guid categoryId, CancellationToken cancellationToken);
    Task<bool> NameExistsAsync(Guid businessId, string name, Guid? excludingId, CancellationToken cancellationToken);
    Task<bool> HasProductsAsync(Guid businessId, Guid categoryId, CancellationToken cancellationToken);
    Task AddAsync(Category category, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IProductRepository
{
    Task<bool> IsBusinessOwnerAsync(Guid businessId, Guid userId, CancellationToken cancellationToken);
    Task<bool> CategoryExistsAsync(Guid businessId, Guid categoryId, CancellationToken cancellationToken);
    Task<Product?> GetByClientRequestIdAsync(Guid businessId, Guid clientRequestId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Product>> ListAsync(Guid businessId, string? search, Guid? categoryId, CancellationToken cancellationToken);
    Task<Product?> GetAsync(Guid businessId, Guid productId, CancellationToken cancellationToken);
    Task<bool> SkuExistsAsync(Guid businessId, string sku, Guid? excludingId, CancellationToken cancellationToken);
    Task<bool> BarcodeExistsAsync(Guid businessId, string barcode, Guid? excludingId, CancellationToken cancellationToken);
    Task AddAsync(Product product, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IStockMovementRepository
{
    Task<bool> IsBusinessOwnerAsync(Guid businessId, Guid userId, CancellationToken cancellationToken);
    Task<StockMovement?> GetByClientRequestIdAsync(Guid businessId, Guid clientRequestId, CancellationToken cancellationToken);
    Task<IReadOnlyList<StockMovement>> ListAsync(Guid businessId, Guid productId, CancellationToken cancellationToken);
    Task AddAsync(StockMovement movement, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface ICategoryService
{
    Task<IReadOnlyList<Category>> ListAsync(Guid businessId, Guid userId, CancellationToken cancellationToken);
    Task<Category?> GetAsync(Guid businessId, Guid categoryId, Guid userId, CancellationToken cancellationToken);
    Task<Category> CreateAsync(Guid businessId, Guid userId, CategoryCommand command, CancellationToken cancellationToken);
    Task<Category?> UpdateAsync(Guid businessId, Guid categoryId, Guid userId, CategoryCommand command, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid businessId, Guid categoryId, Guid userId, CancellationToken cancellationToken);
}

public interface IProductService
{
    Task<IReadOnlyList<Product>> ListAsync(Guid businessId, Guid userId, string? search, Guid? categoryId, CancellationToken cancellationToken);
    Task<Product?> GetAsync(Guid businessId, Guid productId, Guid userId, CancellationToken cancellationToken);
    Task<Product> CreateAsync(Guid businessId, Guid userId, CreateProductCommand command, CancellationToken cancellationToken);
    Task<Product?> UpdateAsync(Guid businessId, Guid productId, Guid userId, ProductCommand command, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid businessId, Guid productId, Guid userId, CancellationToken cancellationToken);
}

public interface IStockMovementService
{
    Task<IReadOnlyList<StockMovement>> ListAsync(Guid businessId, Guid productId, Guid userId, CancellationToken cancellationToken);
    Task<StockMovement> CreateAsync(Guid businessId, Guid productId, Guid userId, StockMovementCommand command, CancellationToken cancellationToken);
}

public sealed class CatalogValidationException(string message) : Exception(message);
public sealed class PosnexResourceNotFoundException(string message) : Exception(message);
