namespace Posnex.Api.Contracts.Sync;

public sealed record SyncAddressRequest(
    string? Street,
    string? City,
    string? State,
    string? ZipCode,
    string? Country,
    decimal? Latitude,
    decimal? Longitude,
    string? Notes);

public sealed record SyncCashPaymentRequest(decimal Amount, decimal Discount);

public sealed record SyncOrderItemRequest(Guid ProductId, int Quantity, decimal UnitPrice);

/// <summary>ClientRequestId: UUID generado en el dispositivo al capturar; es la llave de idempotencia.</summary>
public sealed record SyncOrderRequest(
    Guid ClientRequestId,
    string? Kind,                       // "sale" (default) | "delivery"
    DateTimeOffset? CapturedAt,
    string? CustomerName,
    string? CustomerPhone,
    SyncAddressRequest? DropoffAddress,
    IReadOnlyList<SyncOrderItemRequest>? Items,
    SyncCashPaymentRequest? CashPayment = null);

public sealed record SyncOrdersRequest(IReadOnlyList<SyncOrderRequest>? Orders);
