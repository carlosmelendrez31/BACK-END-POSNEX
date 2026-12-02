using Posnex.BLL.Catalog;
using Posnex.Entities;

namespace Posnex.Api.Contracts.Catalog;

public sealed record ProductResponse(
    Guid Id,
    string Name,
    string? Sku,
    decimal Price,
    bool TrackStock,
    int Stock,
    bool IsActive,
    DateTimeOffset UpdatedAt)
{
    public static ProductResponse From(Product product) => new(
        product.Id, product.Name, product.Sku, product.Price,
        product.TrackStock, product.Stock, product.IsActive, product.UpdatedAt);
}

/// <summary>Cursor: guárdalo y mándalo como ?since= en la siguiente sincronización.</summary>
public sealed record CatalogResponse(IReadOnlyList<ProductResponse> Items, DateTimeOffset? Cursor)
{
    public static CatalogResponse From(CatalogDelta delta) =>
        new(delta.Items.Select(ProductResponse.From).ToArray(), delta.Cursor);
}
