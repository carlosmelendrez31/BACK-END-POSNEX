using System.Text.RegularExpressions;
using Posnex.Entities;

namespace Posnex.BLL.Catalog;

public sealed class ProductService(
    IProductRepository repository,
    IStockMovementRepository movementRepository) : IProductService
{
    public async Task<IReadOnlyList<Product>> ListAsync(
        Guid businessId, Guid userId, string? search, Guid? categoryId, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        return await repository.ListAsync(businessId, search?.Trim(), categoryId, cancellationToken);
    }

    public async Task<Product?> GetAsync(Guid businessId, Guid productId, Guid userId, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        return await repository.GetAsync(businessId, productId, cancellationToken);
    }

    public async Task<Product> CreateAsync(
        Guid businessId, Guid userId, CreateProductCommand command, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        if (command.ClientRequestId is Guid clientRequestId)
        {
            var existing = await repository.GetByClientRequestIdAsync(businessId, clientRequestId, cancellationToken);
            if (existing is not null) return existing;
        }
        Validate(command.Product, command.InitialStock);
        if (!await repository.CategoryExistsAsync(businessId, command.Product.CategoryId, cancellationToken))
            throw new CatalogValidationException("Selecciona una categoría activa de este negocio.");
        var sku = command.Product.Sku.Trim();
        if (await repository.SkuExistsAsync(businessId, sku, null, cancellationToken))
            throw new CatalogValidationException("Ya existe un producto con ese SKU en este negocio.");
        var barcode = Normalize(command.Product.Barcode);
        if (barcode is not null && await repository.BarcodeExistsAsync(businessId, barcode, null, cancellationToken))
            throw new CatalogValidationException("Ya existe un producto con ese código de barras en este negocio.");

        var now = DateTimeOffset.UtcNow;
        var product = new Product(Guid.NewGuid(), businessId, command.Product.CategoryId,
            command.Product.Name.Trim(), command.Product.Brand.Trim(), sku,
            barcode, command.Product.Cost, command.Product.Price,
            command.InitialStock, command.Product.MinimumStock, Normalize(command.Product.ImageUrl), now,
            command.ClientRequestId, command.Product.TrackStock ?? true, command.Product.IsActive ?? true);
        await repository.AddAsync(product, cancellationToken);
        if (command.InitialStock > 0)
        {
            await movementRepository.AddAsync(new StockMovement(Guid.NewGuid(), businessId, product.Id, userId,
                StockMovementType.Initial, command.InitialStock, 0, command.InitialStock, "Existencia inicial", now), cancellationToken);
        }
        await repository.SaveChangesAsync(cancellationToken);
        return await repository.GetAsync(businessId, product.Id, cancellationToken) ?? product;
    }

    public async Task<Product?> UpdateAsync(
        Guid businessId, Guid productId, Guid userId, ProductCommand command, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        var product = await repository.GetAsync(businessId, productId, cancellationToken);
        if (product is null) return null;
        Validate(command, command.Stock);
        if (!await repository.CategoryExistsAsync(businessId, command.CategoryId, cancellationToken))
            throw new CatalogValidationException("Selecciona una categoría activa de este negocio.");
        var sku = command.Sku.Trim();
        if (await repository.SkuExistsAsync(businessId, sku, productId, cancellationToken))
            throw new CatalogValidationException("Ya existe un producto con ese SKU en este negocio.");
        var barcode = Normalize(command.Barcode);
        if (barcode is not null && await repository.BarcodeExistsAsync(businessId, barcode, productId, cancellationToken))
            throw new CatalogValidationException("Ya existe un producto con ese código de barras en este negocio.");
        var now = DateTimeOffset.UtcNow;
        if (command.Stock is int requestedStock && requestedStock != product.Stock)
        {
            var delta = requestedStock - product.Stock;
            var previousStock = product.ApplyStockDelta(delta, now);
            await movementRepository.AddAsync(new StockMovement(Guid.NewGuid(), businessId, productId, userId,
                delta > 0 ? StockMovementType.Entry : StockMovementType.Exit, delta, previousStock,
                product.Stock, "Ajuste de existencias", now), cancellationToken);
        }
        product.UpdateDetails(command.CategoryId, command.Name.Trim(), command.Brand.Trim(), sku,
            barcode, command.Cost, command.Price, command.MinimumStock,
            Normalize(command.ImageUrl), now, command.TrackStock, command.IsActive);
        await repository.SaveChangesAsync(cancellationToken);
        return await repository.GetAsync(businessId, product.Id, cancellationToken) ?? product;
    }

    public async Task<bool> DeleteAsync(Guid businessId, Guid productId, Guid userId, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        var product = await repository.GetAsync(businessId, productId, cancellationToken);
        if (product is null) return false;
        product.SoftDelete(DateTimeOffset.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task EnsureOwnerAsync(Guid businessId, Guid userId, CancellationToken cancellationToken)
    {
        if (!await repository.IsBusinessOwnerAsync(businessId, userId, cancellationToken))
            throw new PosnexResourceNotFoundException("No se encontró el negocio.");
    }

    private static void Validate(ProductCommand command, int? initialStock)
    {
        if (string.IsNullOrWhiteSpace(command.Name) || command.Name.Trim().Length > 160)
            throw new CatalogValidationException("El nombre es obligatorio y admite hasta 160 caracteres.");
        if (string.IsNullOrWhiteSpace(command.Brand) || command.Brand.Trim().Length > 120)
            throw new CatalogValidationException("La marca es obligatoria y admite hasta 120 caracteres.");
        if (string.IsNullOrWhiteSpace(command.Sku) || command.Sku.Trim().Length > 64)
            throw new CatalogValidationException("El SKU es obligatorio y admite hasta 64 caracteres.");
        if (command.Barcode?.Length > 64)
            throw new CatalogValidationException("El código de barras admite hasta 64 caracteres.");
        const decimal maximumMoney = 9_999_999_999.99m;
        if (command.Cost < 0 || command.Cost > maximumMoney || command.Price <= 0 || command.Price > maximumMoney)
            throw new CatalogValidationException("El costo no puede ser negativo, el precio debe ser mayor que cero y ambos deben caber en el rango permitido.");
        if (command.MinimumStock < 0 || initialStock < 0)
            throw new CatalogValidationException("Las existencias no pueden ser negativas.");
        if (command.ImageUrl is not null && !IsHttpsUrl(command.ImageUrl))
            throw new CatalogValidationException("La imagen debe ser una URL HTTPS válida.");
    }

    private static bool IsHttpsUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
