using Posnex.Entities;

namespace Posnex.BLL.Catalog;

/// <summary>Cambios del catálogo + cursor para la siguiente sincronización incremental.</summary>
public sealed record CatalogDelta(IReadOnlyList<Product> Items, DateTimeOffset? Cursor);

public interface ICatalogRepository
{
    Task<IReadOnlyList<Product>> ListChangesAsync(
        Guid businessId, Guid userId, DateTimeOffset? since, CancellationToken cancellationToken);
}

public interface ICatalogService
{
    Task<CatalogDelta> GetChangesAsync(
        Guid businessId, Guid userId, DateTimeOffset? since, CancellationToken cancellationToken);
}
