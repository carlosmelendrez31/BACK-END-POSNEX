using Microsoft.EntityFrameworkCore;
using Npgsql;
using Posnex.BLL.Catalog;
using Posnex.BLL.Common;
using Posnex.DAL.Persistence;
using Posnex.Entities;

namespace Posnex.DAL.Catalog;

public sealed class CatalogRepository(PosnexDbContext dbContext) : ICatalogRepository
{
    public async Task<IReadOnlyList<Product>> ListChangesAsync(
        Guid businessId, Guid userId, DateTimeOffset? since, CancellationToken cancellationToken)
    {
        // Npgsql exige offset 0 para timestamptz.
        var sinceUtc = since?.ToUniversalTime();

        try
        {
            // fn_catalog_changes valida que el usuario sea miembro activo del negocio.
            return await dbContext.Products
                .FromSql($"select * from fn_catalog_changes({businessId}, {userId}, {sinceUtc}::timestamptz)")
                .IgnoreQueryFilters()
                .AsNoTracking()
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex) when (IsForbidden(ex))
        {
            throw new BusinessAccessDeniedException();
        }
    }

    private static bool IsForbidden(Exception ex) =>
        ex is PostgresException { SqlState: PostgresErrorCodes.InsufficientPrivilege }
        || ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.InsufficientPrivilege };
}
