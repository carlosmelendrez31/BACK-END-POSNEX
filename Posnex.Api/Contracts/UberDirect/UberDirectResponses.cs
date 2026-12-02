using System.Text.Json;
using Posnex.BLL.UberDirect;

namespace Posnex.Api.Contracts.UberDirect;

/// <summary>Cotización almacenada para un pedido y su fecha límite.</summary>
public sealed record UberDeliveryQuoteResponse(
    Guid Id,
    Guid OrderId,
    int FeeCents,
    string Currency,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? DropoffEta)
{
    public static UberDeliveryQuoteResponse From(UberDeliveryQuote quote) => new(
        quote.Id, quote.OrderId, quote.FeeCents, quote.Currency, quote.ExpiresAt, quote.DropoffEta);
}

/// <summary>Estado y datos de seguimiento de una entrega de Uber Direct.</summary>
public sealed record UberDeliveryResponse(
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
    JsonElement? Courier)
{
    public static UberDeliveryResponse From(UberDelivery delivery)
    {
        JsonElement? courier = null;
        if (delivery.CourierJson is not null)
        {
            using var document = JsonDocument.Parse(delivery.CourierJson);
            courier = document.RootElement.Clone();
        }

        return new UberDeliveryResponse(
            delivery.Id,
            delivery.OrderId,
            delivery.UberDeliveryId,
            delivery.Status,
            delivery.UberStatus,
            delivery.TrackingUrl,
            delivery.FeeCents,
            delivery.Currency,
            delivery.DeliveredAt,
            delivery.UpdatedAt,
            courier);
    }
}

/// <summary>Resultado de procesar un webhook firmado de Uber Direct.</summary>
public sealed record UberWebhookResponse(string Result, Guid? DeliveryId, string? Status);
