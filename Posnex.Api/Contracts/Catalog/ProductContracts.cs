using System.ComponentModel.DataAnnotations;
using Posnex.Entities;

namespace Posnex.Api.Contracts.Catalog;

public sealed class ProductRequest
{
    [Required]
    public Guid CategoryId { get; init; }

    [Required, StringLength(160, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    [Required, StringLength(120, MinimumLength = 1)]
    public string Brand { get; init; } = string.Empty;

    [Required, StringLength(64, MinimumLength = 1)]
    public string Sku { get; init; } = string.Empty;

    [StringLength(64)]
    public string? Barcode { get; init; }

    public decimal Cost { get; init; }

    public decimal Price { get; init; }

    [Range(0, int.MaxValue)]
    public int MinStock { get; init; }

    [StringLength(2048)]
    public string? ImageUrl { get; init; }

    [Range(0, int.MaxValue)]
    public int InitialStock { get; init; }

    public bool? TrackStock { get; init; }
    public bool? IsActive { get; init; }

    [Range(0, int.MaxValue)]
    public int? Stock { get; init; }

    [Range(0, int.MaxValue)]
    public int? MinimumStock { get; init; }

    public Guid? ClientRequestId { get; init; }
}

public sealed record ProductResponse(Guid Id, Guid BusinessId, Guid CategoryId, string CategoryName,
    string Name, string Brand, string Sku, string? Barcode, decimal Cost, decimal Price,
    int Stock, int MinStock, string? ImageUrl, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    bool TrackStock, bool IsActive)
{
    public int MinimumStock => MinStock;

    public static ProductResponse From(Product product) => new(product.Id, product.BusinessId,
        product.CategoryId, product.Category.Name, product.Name, product.Brand, product.Sku,
        product.Barcode, product.Cost, product.Price, product.Stock, product.MinimumStock,
        product.ImageUrl, product.CreatedAt, product.UpdatedAt, product.TrackStock, product.IsActive);
}

public sealed class StockMovementRequest
{
    [Required, RegularExpression("^(?i:Entry|Exit)$")]
    public string Type { get; init; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int Quantity { get; init; }

    [StringLength(250)]
    public string? Note { get; init; }

    public Guid? ClientRequestId { get; init; }
}

public sealed record StockMovementResponse(Guid Id, Guid BusinessId, Guid ProductId, string Type,
    int Quantity, int StockBefore, int StockAfter, string? Note, DateTimeOffset CreatedAt)
{
    public static StockMovementResponse From(StockMovement movement) => new(movement.Id,
        movement.BusinessId, movement.ProductId, movement.Type.ToString(), Math.Abs(movement.QuantityDelta),
        movement.StockBefore, movement.StockAfter, movement.Note, movement.CreatedAt);
}
