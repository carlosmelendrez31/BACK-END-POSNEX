using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Posnex.BLL.UberDirect;

namespace Posnex.Api.Infrastructure;

public sealed class UberDirectProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<UberDirectOptions> options,
    ILogger<UberDirectProvider> logger) : IUberDirectProvider
{
    private const string AuthClientName = "UberDirectAuth";
    private const string ApiClientName = "UberDirectApi";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly SemaphoreSlim tokenLock = new(1, 1);
    private string? accessToken;
    private DateTimeOffset tokenExpiresAt;

    public async Task<UberProviderQuote> CreateQuoteAsync(
        UberAddress pickupAddress, UberAddress dropoffAddress, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(ApiClientName);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"v1/customers/{Uri.EscapeDataString(GetCustomerId())}/delivery_quotes");
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", await GetAccessTokenAsync(cancellationToken));
        request.Content = JsonContent.Create(new
        {
            pickup_address = SerializeAddress(pickupAddress),
            pickup_latitude = pickupAddress.Latitude,
            pickup_longitude = pickupAddress.Longitude,
            dropoff_address = SerializeAddress(dropoffAddress),
            dropoff_latitude = dropoffAddress.Latitude,
            dropoff_longitude = dropoffAddress.Longitude
        }, options: JsonOptions);

        using var response = await SendAsync(client, request, cancellationToken);
        using var document = await ReadJsonAsync(response, cancellationToken);
        var root = document.RootElement;
        var quoteId = RequiredString(root, "id");
        var currency = RequiredString(root, "currency");
        if (!root.TryGetProperty("fee", out var fee) || !fee.TryGetInt32(out var feeCents)
            || feeCents < 0
            || !root.TryGetProperty("expires", out var expires)
            || expires.ValueKind != JsonValueKind.String
            || !DateTimeOffset.TryParse(expires.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var expiresAt))
            throw InvalidResponse("Uber Direct devolvió una cotización incompleta.");
        if (quoteId.Length > 128 || currency.Length > 3)
            throw InvalidResponse("Uber Direct devolvió identificadores o moneda inválidos.");

        DateTimeOffset? dropoffEta = null;
        if (root.TryGetProperty("dropoff_eta", out var eta)
            && eta.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(eta.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsedEta))
            dropoffEta = parsedEta;

        return new UberProviderQuote(quoteId, feeCents, currency, expiresAt, dropoffEta);
    }

    public async Task<UberProviderDelivery> CreateDeliveryAsync(
        UberDeliveryCreateCommand command, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(ApiClientName);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"v1/customers/{Uri.EscapeDataString(GetCustomerId())}/deliveries");
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", await GetAccessTokenAsync(cancellationToken));
        request.Content = JsonContent.Create(new
        {
            quote_id = command.UberQuoteId,
            external_id = command.ExternalId,
            pickup_address = SerializeAddress(command.PickupAddress),
            pickup_name = command.PickupName,
            pickup_phone_number = command.PickupPhoneNumber,
            pickup_latitude = command.PickupAddress.Latitude,
            pickup_longitude = command.PickupAddress.Longitude,
            dropoff_address = SerializeAddress(command.DropoffAddress),
            dropoff_name = command.DropoffName,
            dropoff_phone_number = command.DropoffPhoneNumber,
            dropoff_latitude = command.DropoffAddress.Latitude,
            dropoff_longitude = command.DropoffAddress.Longitude,
            dropoff_notes = command.DropoffAddress.Notes,
            manifest_items = command.ManifestItems.Select(item => new
            {
                name = item.Name,
                quantity = item.Quantity,
                weight = item.Weight,
                dimensions = item.Dimensions is null ? null : new
                {
                    length = item.Dimensions.Length,
                    height = item.Dimensions.Height,
                    depth = item.Dimensions.Depth
                }
            })
        }, options: JsonOptions);

        using var response = await SendAsync(client, request, cancellationToken);
        using var document = await ReadJsonAsync(response, cancellationToken);
        var root = document.RootElement;
        var deliveryId = RequiredString(root, "id");
        var status = RequiredString(root, "status");
        var trackingUrl = OptionalString(root, "tracking_url");
        var currency = OptionalString(root, "currency");
        int? feeCents = root.TryGetProperty("fee", out var fee) && fee.TryGetInt32(out var parsedFee)
            ? parsedFee
            : null;
        if (deliveryId.Length > 128 || status.Length > 32
            || (trackingUrl?.Length > 2048)
            || (currency?.Length > 3)
            || feeCents is < 0)
            throw InvalidResponse("Uber Direct devolvió datos de entrega inválidos.");

        return new UberProviderDelivery(deliveryId, status, trackingUrl, feeCents, currency);
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(accessToken) && tokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1))
            return accessToken;

        await tokenLock.WaitAsync(cancellationToken);
        try
        {
            if (!string.IsNullOrWhiteSpace(accessToken) && tokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1))
                return accessToken;

            var configured = options.Value;
            if (string.IsNullOrWhiteSpace(configured.ClientId)
                || string.IsNullOrWhiteSpace(configured.ClientSecret))
                throw new UberDirectNotConfiguredException();

            using var request = new HttpRequestMessage(HttpMethod.Post, "https://auth.uber.com/oauth/v2/token")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["client_id"] = configured.ClientId,
                    ["client_secret"] = configured.ClientSecret,
                    ["grant_type"] = "client_credentials",
                    ["scope"] = "eats.deliveries"
                })
            };

            using var response = await SendAsync(
                httpClientFactory.CreateClient(AuthClientName), request, cancellationToken);
            using var document = await ReadJsonAsync(response, cancellationToken);
            var root = document.RootElement;
            var token = RequiredString(root, "access_token");
            if (!root.TryGetProperty("expires_in", out var expiresIn) || !expiresIn.TryGetInt32(out var lifetimeSeconds))
                throw InvalidResponse("Uber Direct devolvió un token sin expiración válida.");

            accessToken = token;
            tokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(Math.Max(0, lifetimeSeconds - 60));
            return accessToken;
        }
        finally
        {
            tokenLock.Release();
        }
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpClient client, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await client.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode) return response;

            logger.LogWarning("Uber Direct returned HTTP {StatusCode}.", (int)response.StatusCode);
            response.Dispose();
            throw new UberDirectProviderException();
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Uber Direct request failed before receiving a response.");
            throw new UberDirectProviderException();
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Uber Direct request timed out.");
            throw new UberDirectProviderException();
        }
    }

    private static async Task<JsonDocument> ReadJsonAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        }
        catch (JsonException)
        {
            throw InvalidResponse("Uber Direct devolvió una respuesta inválida.");
        }
    }

    private string GetCustomerId()
    {
        var customerId = options.Value.CustomerId;
        return string.IsNullOrWhiteSpace(customerId)
            ? throw new UberDirectNotConfiguredException()
            : customerId;
    }

    private static string SerializeAddress(UberAddress address) => JsonSerializer.Serialize(new
    {
        street_address = new[] { address.Street, address.Street2 ?? string.Empty },
        state = address.State,
        city = address.City,
        zip_code = address.ZipCode,
        country = address.Country
    });

    private static string RequiredString(JsonElement element, string propertyName) =>
        OptionalString(element, propertyName)
        ?? throw InvalidResponse($"Uber Direct devolvió una respuesta sin '{propertyName}'.");

    private static string? OptionalString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static UberDirectProviderException InvalidResponse(string message)
        => new(message);
}
