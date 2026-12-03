
using System.Text.RegularExpressions;
using Posnex.BLL.Businesses;

namespace Posnex.BLL.Products;

public sealed class ProductService(IProductRepository repository) : IProductService
{
    private const decimal MaxDatabaseAmount = 9_999_999_999.99m;

    private static readonly Regex SafeImageUrl = new(
        @"^https://",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public Task<IReadOnlyList<ProductResponse>> ListAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        ValidateIdentity(businessId, userId);

        return repository.ListAsync(
            businessId,
            userId,
            cancellationToken);
    }

    public Task<IReadOnlyList<CategoryResponse>> ListCategoriesAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        ValidateIdentity(businessId, userId);

        return repository.ListCategoriesAsync(
            businessId,
            userId,
            cancellationToken);
    }

    public async Task<ProductResponse> CreateAsync(
        Guid businessId,
        Guid userId,
        CreateProductCommand command,
        CancellationToken cancellationToken)
    {
        ValidateIdentity(businessId, userId);

        if (command is null)
            throw new BusinessValidationException(
                "La información del producto es obligatoria.");

        ValidateProduct(
            command.CategoryId,
            command.Name,
            command.Sku,
            command.Brand,
            command.Barcode,
            command.Cost,
            command.Price,
            command.Stock,
            command.MinimumStock,
            command.ImageUrl);

        var normalized = command with
        {
            Name = command.Name.Trim(),
            Sku = command.Sku.Trim(),
            Brand = command.Brand.Trim(),
            Barcode = NormalizeOptionalText(command.Barcode),
            ImageUrl = NormalizeOptionalText(command.ImageUrl)
        };

        var product = await repository.CreateAsync(
            businessId,
            userId,
            normalized,
            cancellationToken);

        if (product is null)
            throw new BusinessValidationException(
                "No se pudo crear el producto. Verifica que la categoría pertenezca a este negocio.");

        return product;
    }

    public async Task<ProductResponse?> UpdateAsync(
        Guid businessId,
        Guid userId,
        Guid productId,
        UpdateProductCommand command,
        CancellationToken cancellationToken)
    {
        ValidateIdentity(businessId, userId);

        if (productId == Guid.Empty)
            throw new BusinessValidationException(
                "El identificador del producto no es válido.");

        if (command is null)
            throw new BusinessValidationException(
                "La información del producto es obligatoria.");

        ValidateProduct(
            command.CategoryId,
            command.Name,
            command.Sku,
            command.Brand,
            command.Barcode,
            command.Cost,
            command.Price,
            command.Stock,
            command.MinimumStock,
            command.ImageUrl);

        var normalized = command with
        {
            Name = command.Name.Trim(),
            Sku = command.Sku.Trim(),
            Brand = command.Brand.Trim(),
            Barcode = NormalizeOptionalText(command.Barcode),
            ImageUrl = NormalizeOptionalText(command.ImageUrl)
        };

        return await repository.UpdateAsync(
            businessId,
            userId,
            productId,
            normalized,
            cancellationToken);
    }

    public Task<bool> DeleteAsync(
        Guid businessId,
        Guid userId,
        Guid productId,
        CancellationToken cancellationToken)
    {
        ValidateIdentity(businessId, userId);

        if (productId == Guid.Empty)
            throw new BusinessValidationException(
                "El identificador del producto no es válido.");

        return repository.DeleteAsync(
            businessId,
            userId,
            productId,
            cancellationToken);
    }

    private static void ValidateIdentity(Guid businessId, Guid userId)
    {
        if (businessId == Guid.Empty)
            throw new BusinessValidationException(
                "El negocio es obligatorio.");

        if (userId == Guid.Empty)
            throw new BusinessValidationException(
                "El usuario no es válido.");
    }

    private static void ValidateProduct(
        Guid categoryId,
        string name,
        string sku,
        string brand,
        string? barcode,
        decimal cost,
        decimal price,
        int stock,
        int minimumStock,
        string? imageUrl)
    {
        if (categoryId == Guid.Empty)
            throw new BusinessValidationException(
                "Debes seleccionar una categoría.");

        if (string.IsNullOrWhiteSpace(name) ||
            name.Trim().Length > 160)
            throw new BusinessValidationException(
                "El nombre es obligatorio y no puede superar los 160 caracteres.");

        if (string.IsNullOrWhiteSpace(sku) ||
            sku.Trim().Length > 64)
            throw new BusinessValidationException(
                "El SKU es obligatorio y no puede superar los 64 caracteres.");

        if (string.IsNullOrWhiteSpace(brand) ||
            brand.Trim().Length > 120)
            throw new BusinessValidationException(
                "La marca es obligatoria y no puede superar los 120 caracteres.");

        if (barcode?.Trim().Length > 64)
            throw new BusinessValidationException(
                "El código de barras no puede superar los 64 caracteres.");

        if (!IsValidAmount(cost) || cost < 0)
            throw new BusinessValidationException(
                "El costo debe ser un importe válido con máximo dos decimales.");

        if (!IsValidAmount(price) || price < 0)
            throw new BusinessValidationException(
                "El precio debe ser un importe válido con máximo dos decimales.");

        if (stock < 0)
            throw new BusinessValidationException(
                "Las existencias no pueden ser negativas.");

        if (minimumStock < 0)
            throw new BusinessValidationException(
                "El stock mínimo no puede ser negativo.");

        if (!string.IsNullOrWhiteSpace(imageUrl))
        {
            if (imageUrl.Trim().Length > 2048 ||
                !Uri.TryCreate(imageUrl.Trim(), UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps ||
                !SafeImageUrl.IsMatch(imageUrl.Trim()))
            {
                throw new BusinessValidationException(
                    "La imagen debe ser una URL HTTPS válida de máximo 2048 caracteres.");
            }
        }
    }

    private static bool IsValidAmount(decimal amount)
    {
        return amount <= MaxDatabaseAmount &&
               decimal.Round(amount, 2) == amount;
    }

    private static string? NormalizeOptionalText(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }
}
