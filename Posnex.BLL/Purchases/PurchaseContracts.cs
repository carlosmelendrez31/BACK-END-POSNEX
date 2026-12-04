using Posnex.Entities;

namespace Posnex.BLL.Purchases;

public sealed record PurchaseItemCommand(Guid ProductId, int Quantity, decimal UnitCost);

public sealed record CreatePurchaseCommand(
    Guid ClientRequestId, string SupplierName, string? Note, IReadOnlyList<PurchaseItemCommand> Items);

public sealed record UpdatePurchaseCommand(string SupplierName, string? Note);

public interface IPurchaseRepository
{
    Task<bool> IsBusinessOwnerAsync(Guid businessId, Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Purchase>> ListAsync(Guid businessId, CancellationToken cancellationToken);
    Task<Purchase?> GetAsync(Guid businessId, Guid purchaseId, CancellationToken cancellationToken);
    Task<Purchase?> GetByClientRequestIdAsync(Guid businessId, Guid clientRequestId, CancellationToken cancellationToken);
    Task<Purchase> CreateAsync(Guid businessId, Guid userId, CreatePurchaseCommand command, CancellationToken cancellationToken);
    Task<Purchase?> UpdateAsync(Guid businessId, Guid purchaseId, UpdatePurchaseCommand command, CancellationToken cancellationToken);
    Task<Purchase?> CancelAsync(Guid businessId, Guid purchaseId, Guid userId, CancellationToken cancellationToken);
}

public interface IPurchaseService
{
    Task<IReadOnlyList<Purchase>> ListAsync(Guid businessId, Guid userId, CancellationToken cancellationToken);
    Task<Purchase?> GetAsync(Guid businessId, Guid purchaseId, Guid userId, CancellationToken cancellationToken);
    Task<Purchase> CreateAsync(Guid businessId, Guid userId, CreatePurchaseCommand command, CancellationToken cancellationToken);
    Task<Purchase?> UpdateAsync(Guid businessId, Guid purchaseId, Guid userId, UpdatePurchaseCommand command, CancellationToken cancellationToken);
    Task<Purchase?> CancelAsync(Guid businessId, Guid purchaseId, Guid userId, CancellationToken cancellationToken);
}
