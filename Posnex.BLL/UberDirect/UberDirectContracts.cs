namespace Posnex.BLL.UberDirect;

public sealed record UberAddress(
    string Street,
    string? Street2,
    string City,
    string State,
    string ZipCode,
    string Country,
    decimal? Latitude,
    decimal? Longitude,
    string? Notes);

public sealed record UberManifestDimensions(decimal Length, decimal Height, decimal Depth);

public sealed record UberManifestItem(string Name, int Quantity, decimal? Weight, UberManifestDimensions? Dimensions);

public sealed record UberOrderForDelivery(
    Guid Id,
    string Kind,
    string? CustomerName,
    string? CustomerPhone,
    UberAddress? DropoffAddress);

public sealed record UberProviderQuote(
    string UberQuoteId,
    int FeeCents,
    string Currency,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? DropoffEta);

public sealed record UberDeliveryQuote(
    Guid Id,
    Guid OrderId,
    int FeeCents,
    string Currency,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? DropoffEta);

public sealed record UberDeliveryCreateCommand(
    string UberQuoteId,
    string ExternalId,
    string PickupName,
    string PickupPhoneNumber,
    UberAddress PickupAddress,
    string DropoffName,
    string DropoffPhoneNumber,
    UberAddress DropoffAddress,
    IReadOnlyList<UberManifestItem> ManifestItems);

public sealed record UberProviderDelivery(
    string UberDeliveryId,
    string UberStatus,
    string? TrackingUrl,
    int? FeeCents,
    string? Currency);

public sealed record UberDelivery(
    Guid Id,
    Guid OrderId,
    string UberDeliveryId,
    string Status,
    string? UberStatus,
    string? TrackingUrl,
    int? FeeCents,
    string? Currency,
    DateTimeOffset? DeliveredAt,
    DateTimeOffset UpdatedAt,
    string? CourierJson);

public sealed record UberDeliveryCreation(UberDelivery Delivery, bool AlreadyExisted);

public sealed record UberWebhookEvent(
    string UberDeliveryId,
    string DedupeKey,
    string UberStatus,
    DateTimeOffset? OccurredAt,
    string? TrackingUrl,
    string? CourierJson,
    string PayloadJson);

public sealed record UberWebhookResult(string Result, Guid? DeliveryId, string? Status);

public interface IUberDirectProvider
{
    Task<UberProviderQuote> CreateQuoteAsync(
        UberAddress pickupAddress, UberAddress dropoffAddress, CancellationToken cancellationToken);

    Task<UberProviderDelivery> CreateDeliveryAsync(
        UberDeliveryCreateCommand command, CancellationToken cancellationToken);
}

public interface IUberDirectRepository
{
    Task<UberOrderForDelivery?> GetOrderAsync(
        Guid businessId, Guid userId, Guid orderId, CancellationToken cancellationToken);

    Task<Guid> SaveQuoteAsync(
        Guid businessId, Guid userId, Guid orderId, UberProviderQuote quote, CancellationToken cancellationToken);

    Task<string?> GetUberQuoteIdAsync(
        Guid businessId, Guid userId, Guid orderId, Guid quoteId, CancellationToken cancellationToken);

    Task<Guid> SaveDeliveryAsync(
        Guid businessId, Guid userId, Guid orderId, Guid quoteId, UberProviderDelivery delivery,
        CancellationToken cancellationToken);

    Task<UberDelivery?> GetDeliveryAsync(
        Guid businessId, Guid userId, Guid orderId, CancellationToken cancellationToken);

    Task<string> ApplyWebhookAsync(UberWebhookEvent webhookEvent, CancellationToken cancellationToken);
}

public interface IUberDirectService
{
    Task<UberDeliveryQuote?> CreateQuoteAsync(
        Guid businessId, Guid userId, Guid orderId, UberAddress pickupAddress, CancellationToken cancellationToken);

    Task<UberDeliveryCreation?> CreateDeliveryAsync(
        Guid businessId, Guid userId, Guid orderId, Guid quoteId, string pickupName, string pickupPhoneNumber,
        UberAddress pickupAddress, IReadOnlyList<UberManifestItem> manifestItems, CancellationToken cancellationToken);

    Task<UberDelivery?> GetDeliveryAsync(
        Guid businessId, Guid userId, Guid orderId, CancellationToken cancellationToken);

    Task<UberWebhookResult> ApplyWebhookAsync(
        UberWebhookEvent webhookEvent, CancellationToken cancellationToken);
}

public sealed class UberDirectValidationException(string message) : Exception(message);

public sealed class UberDirectNotConfiguredException() : Exception("Uber Direct no está configurado en el servidor.");

public sealed class UberDirectProviderException(string message = "Uber Direct no pudo completar la solicitud.")
    : Exception(message);
