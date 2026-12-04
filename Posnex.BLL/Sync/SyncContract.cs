using System.Text.Json;
using Posnex.Entities;

namespace Posnex.BLL.Sync;

public sealed record SyncAddress(
    string Street,
    string City,
    string State,
    string ZipCode,
    string Country,
    decimal? Latitude,
    decimal? Longitude,
    string? Notes);

public sealed record SyncOrderItemCommand(Guid ProductId, int Quantity, decimal UnitPrice);

public sealed record SyncCashPayment(decimal Amount, decimal Discount);

public sealed record SyncOrderCommand(
    Guid ClientRequestId,
    OrderKind Kind,
    DateTimeOffset CapturedAt,
    string? CustomerName,
    string? CustomerPhone,
    SyncAddress? DropoffAddress,
    IReadOnlyList<SyncOrderItemCommand> Items,
    SyncCashPayment? CashPayment = null);

public enum SyncOrderStatus
{
    Created,
    Duplicate,
    Conflict,
    Rejected
}

public sealed record SyncConflictInfo(string Type, JsonElement Details);

public sealed record SyncOrderResult(
    Guid ClientRequestId,
    SyncOrderStatus Status,
    Guid? OrderId,
    string? Reason,
    IReadOnlyList<SyncConflictInfo> Conflicts);

public interface ISyncRepository
{
    /// <summary>Devuelve un resultado por pedido, en el mismo orden en que se enviaron.</summary>
    Task<IReadOnlyList<SyncOrderResult>> SyncOrdersAsync(
        Guid businessId, Guid userId, IReadOnlyList<SyncOrderCommand> orders, CancellationToken cancellationToken);
}

public interface ISyncService
{
    Task<IReadOnlyList<SyncOrderResult>> SyncOrdersAsync(
        Guid businessId, Guid userId, IReadOnlyList<SyncOrderCommand> orders, CancellationToken cancellationToken);
}

public sealed class SyncValidationException(string message) : Exception(message);
