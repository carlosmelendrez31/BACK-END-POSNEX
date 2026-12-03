
using Posnex.BLL.Businesses;
using Posnex.BLL.Products;

namespace Posnex.Api.Contracts.Products;

public sealed record CreateProductRequest(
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

public sealed record UpdateProductRequest(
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

public static class ProductRequestMapping
{
    public static CreateProductCommand ToCommand(
        this CreateProductRequest request)
    {
        if (request is null)
            throw new BusinessValidationException(
                "La información del producto es obligatoria.");

        return new CreateProductCommand(
            request.CategoryId,
            request.Name,
            request.Sku,
            request.Brand,
            request.Barcode,
            request.Cost,
            request.Price,
            request.Stock,
            request.MinimumStock,
            request.TrackStock,
            request.IsActive,
            request.ImageUrl);
    }

    public static UpdateProductCommand ToCommand(
        this UpdateProductRequest request)
    {
        if (request is null)
            throw new BusinessValidationException(
                "La información del producto es obligatoria.");

        return new UpdateProductCommand(
            request.CategoryId,
            request.Name,
            request.Sku,
            request.Brand,
            request.Barcode,
            request.Cost,
            request.Price,
            request.Stock,
            request.MinimumStock,
            request.TrackStock,
            request.IsActive,
            request.ImageUrl);
    }
}
