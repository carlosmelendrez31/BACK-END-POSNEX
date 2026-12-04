using Posnex.BLL.Catalog;
using Posnex.Entities;

namespace Posnex.BLL.Purchases;

public sealed class PurchaseService(IPurchaseRepository repository) : IPurchaseService
{
    private const int MaximumItems = 100;
    private const int MaximumQuantity = 1_000_000;
    private const decimal MaximumMoney = 9_999_999_999.99m;

    public async Task<IReadOnlyList<Purchase>> ListAsync(Guid businessId, Guid userId, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        return await repository.ListAsync(businessId, cancellationToken);
    }

    public async Task<Purchase?> GetAsync(Guid businessId, Guid purchaseId, Guid userId, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        return await repository.GetAsync(businessId, purchaseId, cancellationToken);
    }

    public async Task<Purchase> CreateAsync(
        Guid businessId, Guid userId, CreatePurchaseCommand command, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        Validate(command);
        var normalized = command with
        {
            SupplierName = ValidateSupplier(command.SupplierName),
            Note = ValidateNote(command.Note)
        };
        var existing = await repository.GetByClientRequestIdAsync(businessId, command.ClientRequestId, cancellationToken);
        var purchase = existing ?? await repository.CreateAsync(businessId, userId, normalized, cancellationToken);
        EnsureSameRequest(purchase, normalized);
        return purchase;
    }

    public async Task<Purchase?> UpdateAsync(
        Guid businessId, Guid purchaseId, Guid userId, UpdatePurchaseCommand command, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        return await repository.UpdateAsync(businessId, purchaseId,
            new UpdatePurchaseCommand(ValidateSupplier(command.SupplierName), ValidateNote(command.Note)), cancellationToken);
    }

    public async Task<Purchase?> CancelAsync(Guid businessId, Guid purchaseId, Guid userId, CancellationToken cancellationToken)
    {
        await EnsureOwnerAsync(businessId, userId, cancellationToken);
        return await repository.CancelAsync(businessId, purchaseId, userId, cancellationToken);
    }

    private async Task EnsureOwnerAsync(Guid businessId, Guid userId, CancellationToken cancellationToken)
    {
        if (!await repository.IsBusinessOwnerAsync(businessId, userId, cancellationToken))
            throw new PosnexResourceNotFoundException("No se encontró el negocio.");
    }

    private static void Validate(CreatePurchaseCommand command)
    {
        if (command.ClientRequestId == Guid.Empty)
            throw new CatalogValidationException("El identificador de solicitud es obligatorio.");
        if (command.Items.Count is 0 or > MaximumItems)
            throw new CatalogValidationException($"La compra debe tener entre 1 y {MaximumItems} productos.");
        if (command.Items.Select(item => item.ProductId).Distinct().Count() != command.Items.Count)
            throw new CatalogValidationException("No repitas productos en la compra; suma sus cantidades.");
        if (command.Items.Any(item => item.Quantity is <= 0 or > MaximumQuantity))
            throw new CatalogValidationException($"Cada cantidad debe estar entre 1 y {MaximumQuantity}.");
        if (command.Items.Any(item => item.UnitCost is < 0 or > MaximumMoney || decimal.Round(item.UnitCost, 2) != item.UnitCost))
            throw new CatalogValidationException("El costo no puede ser negativo y admite hasta dos decimales.");
        if (command.Items.Sum(item => item.Quantity * item.UnitCost) > MaximumMoney)
            throw new CatalogValidationException("El total de la compra excede el límite permitido.");
    }

    private static string ValidateSupplier(string? value)
    {
        var supplier = value?.Trim();
        if (string.IsNullOrEmpty(supplier) || supplier.Length > 120)
            throw new CatalogValidationException("El proveedor es obligatorio y admite hasta 120 caracteres.");
        return supplier;
    }

    private static string? ValidateNote(string? value)
    {
        var note = value?.Trim();
        if (note?.Length > 250)
            throw new CatalogValidationException("La nota admite hasta 250 caracteres.");
        return string.IsNullOrEmpty(note) ? null : note;
    }

    /// <summary>Un reintento devuelve la compra original; el mismo identificador con otros productos se rechaza.</summary>
    private static void EnsureSameRequest(Purchase purchase, CreatePurchaseCommand command)
    {
        var saved = purchase.Items.Select(item => (item.ProductId, item.Quantity, item.UnitCost)).ToHashSet();
        if (!saved.SetEquals(command.Items.Select(item => (item.ProductId, item.Quantity, item.UnitCost))))
            throw new CatalogValidationException("El identificador de la compra ya se utilizó con otros datos.");
    }
}
