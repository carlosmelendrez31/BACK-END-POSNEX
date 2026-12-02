namespace Posnex.BLL.Catalog;

public sealed class CatalogService(ICatalogRepository repository) : ICatalogService
{
    // now() de Postgres es la hora de INICIO de la transacción: una escritura que empezó antes
    // pero confirmó después puede traer un updated_at menor al cursor anterior. Con este traslape
    // no se pierde nada (el cliente hace upsert por id, así que repetir filas es inofensivo).
    private static readonly TimeSpan Overlap = TimeSpan.FromSeconds(5);

    public async Task<CatalogDelta> GetChangesAsync(
        Guid businessId, Guid userId, DateTimeOffset? since, CancellationToken cancellationToken)
    {
        var items = await repository.ListChangesAsync(businessId, userId, since, cancellationToken);
        var cursor = items.Count > 0 ? items.Max(p => p.UpdatedAt) - Overlap : since;
        return new CatalogDelta(items, cursor);
    }
}
