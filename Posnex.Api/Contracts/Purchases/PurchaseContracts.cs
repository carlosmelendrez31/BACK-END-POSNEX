using System.ComponentModel.DataAnnotations;
using Posnex.BLL.Catalog;
using Posnex.BLL.Purchases;
using Posnex.Entities;

namespace Posnex.Api.Contracts.Purchases;

public sealed class CreatePurchaseRequest
{
    [Required]
    public Guid? ClientRequestId { get; init; }

    [Required, StringLength(120, MinimumLength = 1)]
    public string SupplierName { get; init; } = string.Empty;

    [StringLength(250)]
    public string? Note { get; init; }

    [Required, MinLength(1), MaxLength(100)]
    public IReadOnlyList<PurchaseItemRequest> Items { get; init; } = [];

    public CreatePurchaseCommand ToCommand() => new(ClientRequestId ?? Guid.Empty, SupplierName, Note,
        Items.Select(item => item is null
            ? throw new CatalogValidationException("Hay un producto inválido en la compra.")
            : new PurchaseItemCommand(item.ProductId, item.Quantity, item.UnitCost)).ToArray());
}

public sealed record PurchaseItemRequest(Guid ProductId, int Quantity, decimal UnitCost);

public sealed class UpdatePurchaseRequest
{
    [Required, StringLength(120, MinimumLength = 1)]
    public string SupplierName { get; init; } = string.Empty;

    [StringLength(250)]
    public string? Note { get; init; }
}

public sealed record PurchaseItemResponse(Guid ProductId, string ProductName, int Quantity, decimal UnitCost, decimal LineTotal);

public sealed record PurchaseResponse(Guid Id, Guid BusinessId, string Folio, string SupplierName, string? Note,
    string Status, decimal Total, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<PurchaseItemResponse> Items)
{
    public static PurchaseResponse From(Purchase purchase) => new(purchase.Id, purchase.BusinessId, purchase.Folio,
        purchase.SupplierName, purchase.Note, purchase.Status.ToString(), purchase.Total, purchase.CreatedAt,
        purchase.UpdatedAt, purchase.Items.OrderBy(item => item.ProductName).Select(item => new PurchaseItemResponse(
            item.ProductId, item.ProductName, item.Quantity, item.UnitCost, item.LineTotal)).ToArray());
}
