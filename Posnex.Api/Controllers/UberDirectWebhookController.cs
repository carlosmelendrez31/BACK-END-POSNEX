using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Posnex.Api.Contracts.UberDirect;
using Posnex.Api.Infrastructure;
using Posnex.BLL.UberDirect;

namespace Posnex.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/webhooks/uber-direct")]
public sealed class UberDirectWebhookController(
    IUberDirectService uberDirectService,
    IOptions<UberDirectOptions> options) : ControllerBase
{
    private const int MaxPayloadBytes = 1_048_576;

    /// <summary>Recibe actualizaciones de estado firmadas por Uber Direct y las aplica de forma idempotente.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(UberWebhookResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UberWebhookResponse>> Receive(CancellationToken cancellationToken)
    {
        var signingKey = options.Value.WebhookSigningKey;
        if (string.IsNullOrWhiteSpace(signingKey))
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ProblemDetails { Title = "El webhook de Uber Direct no está configurado." });

        var body = await ReadBodyAsync(cancellationToken);
        if (body is null)
            return StatusCode(StatusCodes.Status413PayloadTooLarge,
                new ProblemDetails { Title = "El webhook excede el tamaño permitido." });
        if (body.Length == 0) return BadRequest(new ProblemDetails { Title = "El webhook no contiene JSON." });

        var signature = Request.Headers["x-uber-signature"].FirstOrDefault()
            ?? Request.Headers["x-postmates-signature"].FirstOrDefault();
        if (!IsValidSignature(signingKey, body, signature))
            return Unauthorized(new ProblemDetails { Title = "Firma de webhook inválida." });

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            return BadRequest(new ProblemDetails { Title = "El webhook contiene JSON inválido." });
        }

        using (document)
        {
            var root = document.RootElement;
            if (!TryGetString(root, "kind", out var kind)
                || kind is not ("event.delivery_status" or "event.courier_update"))
                return BadRequest(new ProblemDetails { Title = "Tipo de webhook de Uber Direct no compatible." });

            if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
                return BadRequest(new ProblemDetails { Title = "El webhook no contiene el objeto data." });

            var deliveryId = GetString(root, "delivery_id") ?? GetString(data, "id");
            var status = GetString(data, "status");
            if (string.IsNullOrWhiteSpace(deliveryId) || string.IsNullOrWhiteSpace(status))
                return BadRequest(new ProblemDetails { Title = "Falta delivery_id o status en el webhook." });

            var occurredAt = ParseDateTime(data, "updated") ?? ParseDateTime(root, "created");
            var eventId = GetString(root, "id");
            var dedupeKey = !string.IsNullOrWhiteSpace(eventId)
                ? eventId
                : $"{deliveryId}:{status}:{occurredAt?.ToString("O", CultureInfo.InvariantCulture) ?? "unknown"}";
            if (dedupeKey.Length > 200)
                return BadRequest(new ProblemDetails { Title = "El identificador del evento excede 200 caracteres." });

            var courierJson = data.TryGetProperty("courier", out var courier)
                && courier.ValueKind == JsonValueKind.Object
                    ? courier.GetRawText()
                    : null;

            var webhookEvent = new UberWebhookEvent(
                deliveryId,
                dedupeKey,
                status,
                occurredAt,
                GetString(data, "tracking_url"),
                courierJson,
                Encoding.UTF8.GetString(body));

            var result = await uberDirectService.ApplyWebhookAsync(webhookEvent, cancellationToken);
            return Ok(new UberWebhookResponse(result.Result, result.DeliveryId, result.Status));
        }
    }

    private async Task<byte[]?> ReadBodyAsync(CancellationToken cancellationToken)
    {
        if (Request.ContentLength > MaxPayloadBytes) return null;

        using var buffer = new MemoryStream();
        var chunk = new byte[8_192];
        while (true)
        {
            var read = await Request.Body.ReadAsync(chunk.AsMemory(), cancellationToken);
            if (read == 0) break;
            if (buffer.Length + read > MaxPayloadBytes) return null;
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return buffer.ToArray();
    }

    private static bool IsValidSignature(string key, byte[] payload, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;

        byte[] providedSignature;
        try
        {
            providedSignature = Convert.FromHexString(value);
        }
        catch (FormatException)
        {
            return false;
        }

        var expectedSignature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(key), payload);
        return providedSignature.Length == expectedSignature.Length
            && CryptographicOperations.FixedTimeEquals(providedSignature, expectedSignature);
    }

    private static string? GetString(JsonElement element, string propertyName) =>
        TryGetString(element, propertyName, out var value) ? value : null;

    private static bool TryGetString(JsonElement element, string propertyName, out string value)
    {
        if (element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(propertyName, out var property)
            && property.ValueKind == JsonValueKind.String)
        {
            value = property.GetString()!;
            return true;
        }

        value = string.Empty;
        return false;
    }

    private static DateTimeOffset? ParseDateTime(JsonElement element, string propertyName) =>
        DateTimeOffset.TryParse(
            GetString(element, propertyName),
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var value)
                ? value
                : null;
}
