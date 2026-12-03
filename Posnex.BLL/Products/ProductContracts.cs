
using Posnex.Entities;

namespace Posnex.BLL.Products;

public sealed record CreateProductCommand(
    Guid CategoryId,
    string Name,
    string Sku,
    string Brand,
    string? Barcode,
    decimal Cost,
    decimal Price,
    int Stock,
    int MinimumStock,
    bool TrackStock,
    bool IsActive,
    string? ImageUrl);

public sealed record UpdateProductCommand(
    Guid CategoryId,
    string Name,
    string Sku,
    string Brand,
    string? Barcode,
    decimal Cost,
    decimal Price,
    int Stock,
    int MinimumStock,
    bool TrackStock,
    bool IsActive,
    string? ImageUrl);

public sealed record ProductResponse(
    Guid Id,
    Guid BusinessId,
    Guid CategoryId,
    string CategoryName,
    string Name,
    string Sku,
    string Brand,
    string? Barcode,
    decimal Cost,
    decimal Price,
    int Stock,
    int MinimumStock,
    bool TrackStock,
    bool IsActive,
    string? ImageUrl,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CategoryResponse(
    Guid Id,
    Guid BusinessId,
    string Name,
    string? Description,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public interface IProductRepository
{
    Task<IReadOnlyList<ProductResponse>> ListAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CategoryResponse>> ListCategoriesAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<ProductResponse?> CreateAsync(
        Guid businessId,
        Guid userId,
        CreateProductCommand command,
        CancellationToken cancellationToken);

    Task<ProductResponse?> UpdateAsync(
        Guid businessId,
        Guid userId,
        Guid productId,
        UpdateProductCommand command,
        CancellationToken cancellationToken);

    Task<bool> DeleteAsync(
        Guid businessId,
        Guid userId,
        Guid productId,
        CancellationToken cancellationToken);
}

public interface IProductService
{
    Task<IReadOnlyList<ProductResponse>> ListAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CategoryResponse>> ListCategoriesAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<ProductResponse> CreateAsync(
        Guid businessId,
        Guid userId,
        CreateProductCommand command,
        CancellationToken cancellationToken);

    Task<ProductResponse?> UpdateAsync(
        Guid businessId,
        Guid userId,
        Guid productId,
        UpdateProductCommand command,
        CancellationToken cancellationToken);

    Task<bool> DeleteAsync(
        Guid businessId,
        Guid userId,
        Guid productId,
        CancellationToken cancellationToken);
}
