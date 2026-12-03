
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Posnex.BLL.Businesses;
using Posnex.BLL.Products;
using Posnex.DAL.Persistence;
using Posnex.Entities;

namespace Posnex.DAL.Products;

public sealed class ProductRepository(PosnexDbContext dbContext)
    : IProductRepository
{
    public async Task<IReadOnlyList<ProductResponse>> ListAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await EnsureMembershipAsync(
            businessId,
            userId,
            requireAdministrator: false,
            cancellationToken);

        return await (
            from product in dbContext.Products.AsNoTracking()
            join category in dbContext.Categories.AsNoTracking()
                on product.CategoryId equals category.Id
            where product.BusinessId == businessId &&
                  category.BusinessId == businessId
            orderby product.Name
            select new ProductResponse(
                product.Id,
                product.BusinessId,
                product.CategoryId,
                category.Name,
                product.Name,
                product.Sku,
                product.Brand,
                product.Barcode,
                product.Cost,
                product.Price,
                product.Stock,
                product.MinimumStock,
                product.TrackStock,
                product.IsActive,
                product.ImageUrl,
                product.CreatedAt,
                product.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CategoryResponse>> ListCategoriesAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await EnsureMembershipAsync(
            businessId,
            userId,
            requireAdministrator: false,
            cancellationToken);

        return await dbContext.Categories
            .AsNoTracking()
            .Where(category => category.BusinessId == businessId)
            .OrderBy(category => category.Name)
            .Select(category => new CategoryResponse(
                category.Id,
                category.BusinessId,
                category.Name,
                category.Description,
                category.CreatedAt,
                category.UpdatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<ProductResponse?> CreateAsync(
        Guid businessId,
        Guid userId,
        CreateProductCommand command,
        CancellationToken cancellationToken)
    {
        await EnsureMembershipAsync(
            businessId,
            userId,
            requireAdministrator: true,
            cancellationToken);

        var categoryExists = await dbContext.Categories
            .AnyAsync(
                category => category.Id == command.CategoryId &&
                            category.BusinessId == businessId,
                cancellationToken);

        if (!categoryExists)
            return null;

        var now = DateTimeOffset.UtcNow;

        var product = new Product(
            businessId,
            command.CategoryId,
            command.Name,
            command.Sku,
            command.Brand,
            command.Barcode,
            command.Cost,
            command.Price,
            command.Stock,
            command.MinimumStock,
            command.TrackStock,
            command.IsActive,
            command.ImageUrl,
            now);

        await dbContext.Products.AddAsync(product, cancellationToken);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (IsDuplicateProductValue(exception))
        {
            throw new BusinessValidationException(
                GetDuplicateMessage(exception));
        }

        return await GetProductResponseAsync(
            businessId,
            product.Id,
            cancellationToken);
    }

    public async Task<ProductResponse?> UpdateAsync(
        Guid businessId,
        Guid userId,
        Guid productId,
        UpdateProductCommand command,
        CancellationToken cancellationToken)
    {
        await EnsureMembershipAsync(
            businessId,
            userId,
            requireAdministrator: true,
            cancellationToken);

        await using var transaction =
            await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var product = await dbContext.Products
            .FirstOrDefaultAsync(
                item => item.Id == productId &&
                        item.BusinessId == businessId,
                cancellationToken);

        if (product is null)
            return null;

        var categoryExists = await dbContext.Categories
            .AnyAsync(
                category => category.Id == command.CategoryId &&
                            category.BusinessId == businessId,
                cancellationToken);

        if (!categoryExists)
            return null;

        var now = DateTimeOffset.UtcNow;
        var previousStock = product.Stock;
        var stockDifference = command.Stock - previousStock;
        var shouldRegisterMovement =
            stockDifference != 0 &&
            (product.TrackStock || command.TrackStock);

        product.Update(
            command.CategoryId,
            command.Name,
            command.Sku,
            command.Brand,
            command.Barcode,
            command.Cost,
            command.Price,
            command.Stock,
            command.MinimumStock,
            command.TrackStock,
            command.IsActive,
            command.ImageUrl,
            now);

        if (shouldRegisterMovement)
        {
            dbContext.StockMovements.Add(new StockMovement(
                businessId,
                product.Id,
                userId,
                "adjustment",
                stockDifference,
                previousStock,
                product.Stock,
                "Ajuste de existencias desde inventario",
                now));
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (IsDuplicateProductValue(exception))
        {
            throw new BusinessValidationException(
                GetDuplicateMessage(exception));
        }

        return await GetProductResponseAsync(
            businessId,
            product.Id,
            cancellationToken);
    }

    public async Task<bool> DeleteAsync(
        Guid businessId,
        Guid userId,
        Guid productId,
        CancellationToken cancellationToken)
    {
        await EnsureMembershipAsync(
            businessId,
            userId,
            requireAdministrator: true,
            cancellationToken);

        var product = await dbContext.Products
            .FirstOrDefaultAsync(
                item => item.Id == productId &&
                        item.BusinessId == businessId,
                cancellationToken);

        if (product is null)
            return false;

        product.SoftDelete(DateTimeOffset.UtcNow);

        await dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    private async Task EnsureMembershipAsync(
        Guid businessId,
        Guid userId,
        bool requireAdministrator,
        CancellationToken cancellationToken)
    {
        var membership = await dbContext.BusinessMemberships
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.BusinessId == businessId &&
                        item.UserId == userId &&
                        item.IsActive,
                cancellationToken);

        if (membership is null)
            throw new BusinessValidationException(
                "No tienes acceso a este negocio.");

        if (requireAdministrator &&
            membership.Role is not (
                BusinessRole.Owner or BusinessRole.Administrator))
        {
            throw new BusinessValidationException(
                "No tienes permisos para administrar el inventario.");
        }
    }

    private Task<ProductResponse?> GetProductResponseAsync(
        Guid businessId,
        Guid productId,
        CancellationToken cancellationToken)
    {
        return (
            from product in dbContext.Products.AsNoTracking()
            join category in dbContext.Categories.AsNoTracking()
                on product.CategoryId equals category.Id
            where product.Id == productId &&
                  product.BusinessId == businessId &&
                  category.BusinessId == businessId
            select new ProductResponse(
                product.Id,
                product.BusinessId,
                product.CategoryId,
                category.Name,
                product.Name,
                product.Sku,
                product.Brand,
                product.Barcode,
                product.Cost,
                product.Price,
                product.Stock,
                product.MinimumStock,
                product.TrackStock,
                product.IsActive,
                product.ImageUrl,
                product.CreatedAt,
                product.UpdatedAt))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static bool IsDuplicateProductValue(
        DbUpdateException exception)
    {
        return exception.InnerException is PostgresException postgres &&
               postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
               postgres.ConstraintName is
                   "IX_products_business_id_sku" or
                   "IX_products_business_id_barcode";
    }

    private static string GetDuplicateMessage(
        DbUpdateException exception)
    {
        if (exception.InnerException is PostgresException postgres)
        {
            return postgres.ConstraintName switch
            {
                "IX_products_business_id_sku" =>
                    "Ya existe un producto con ese SKU en este negocio.",

                "IX_products_business_id_barcode" =>
                    "Ya existe un producto con ese código de barras en este negocio.",

                _ => "Ya existe un producto con esos datos."
            };
        }

        return "Ya existe un producto con esos datos.";
    }
}
