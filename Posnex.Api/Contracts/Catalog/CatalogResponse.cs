using Posnex.BLL.Catalog;
using Posnex.Entities;

namespace Posnex.Api.Contracts.Catalog;

public sealed record CatalogProductResponse(
    Guid Id,
    Guid BusinessId,
    Guid CategoryId,
    string Name,
    string Brand,
    string Sku,
    string? Barcode,
    decimal Cost,
    decimal Price,
    int Stock,
    int MinimumStock,
    string? ImageUrl,
    bool IsDeleted,
    DateTimeOffset UpdatedAt)
{
    public static CatalogProductResponse From(Product product) => new(
        product.Id, product.BusinessId, product.CategoryId, product.Name, product.Brand,
        product.Sku, product.Barcode, product.Cost, product.Price, product.Stock,
        product.MinimumStock, product.ImageUrl, product.IsDeleted, product.UpdatedAt);
}

/// <summary>Cursor: guárdalo y mándalo como ?since= en la siguiente sincronización.</summary>
public sealed record CatalogResponse(IReadOnlyList<CatalogProductResponse> Items, DateTimeOffset? Cursor)
{
    public static CatalogResponse From(CatalogDelta delta) =>
        new(delta.Items.Select(CatalogProductResponse.From).ToArray(), delta.Cursor);
}
