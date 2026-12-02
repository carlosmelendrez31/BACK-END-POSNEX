using System.Text.Json;

namespace Posnex.BLL.UberDirect;

public sealed class UberDirectService(
    IUberDirectRepository repository,
    IUberDirectProvider provider) : IUberDirectService
{
    public async Task<UberDeliveryQuote?> CreateQuoteAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        UberAddress pickupAddress,
        CancellationToken cancellationToken)
    {
        ValidateAddress(pickupAddress, "pickupAddress");

        var order = await repository.GetOrderAsync(businessId, userId, orderId, cancellationToken);
        if (order is null) return null;
        ValidateDeliveryOrder(order);

        var quote = await provider.CreateQuoteAsync(
            pickupAddress, order.DropoffAddress!, cancellationToken);
        if (quote.ExpiresAt <= DateTimeOffset.UtcNow)
            throw new UberDirectProviderException("Uber Direct devolvió una cotización vencida.");
        var id = await repository.SaveQuoteAsync(businessId, userId, orderId, quote, cancellationToken);

        return new UberDeliveryQuote(
            id, orderId, quote.FeeCents, quote.Currency, quote.ExpiresAt, quote.DropoffEta);
    }

    public async Task<UberDeliveryCreation?> CreateDeliveryAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        Guid quoteId,
        string pickupName,
        string pickupPhoneNumber,
        UberAddress pickupAddress,
        IReadOnlyList<UberManifestItem> manifestItems,
        CancellationToken cancellationToken)
    {
        if (quoteId == Guid.Empty) throw new UberDirectValidationException("quoteId es obligatorio.");
        if (string.IsNullOrWhiteSpace(pickupName) || pickupName.Length > 120)
            throw new UberDirectValidationException("pickupName debe tener entre 1 y 120 caracteres.");
        if (string.IsNullOrWhiteSpace(pickupPhoneNumber) || pickupPhoneNumber.Length > 32)
            throw new UberDirectValidationException("pickupPhoneNumber debe tener entre 1 y 32 caracteres.");
        ValidateAddress(pickupAddress, "pickupAddress");
        ValidateManifest(manifestItems);

        var order = await repository.GetOrderAsync(businessId, userId, orderId, cancellationToken);
        if (order is null) return null;
        ValidateDeliveryOrder(order);
        if (string.IsNullOrWhiteSpace(order.CustomerName) || string.IsNullOrWhiteSpace(order.CustomerPhone))
            throw new UberDirectValidationException("El pedido necesita nombre y teléfono del destinatario.");

        var existingDelivery = await repository.GetDeliveryAsync(businessId, userId, orderId, cancellationToken);
        if (existingDelivery is not null && IsActive(existingDelivery.Status))
            return new UberDeliveryCreation(existingDelivery, AlreadyExisted: true);

        var uberQuoteId = await repository.GetUberQuoteIdAsync(
            businessId, userId, orderId, quoteId, cancellationToken);
        if (uberQuoteId is null)
            throw new UberDirectValidationException("La cotización no existe, venció o pertenece a otro pedido.");

        var providerDelivery = await provider.CreateDeliveryAsync(
            new UberDeliveryCreateCommand(
                uberQuoteId,
                $"{businessId:N}:{orderId:N}",
                pickupName.Trim(),
                pickupPhoneNumber.Trim(),
                pickupAddress,
                order.CustomerName.Trim(),
                order.CustomerPhone.Trim(),
                order.DropoffAddress!,
                manifestItems),
            cancellationToken);

        var deliveryId = await repository.SaveDeliveryAsync(
            businessId, userId, orderId, quoteId, providerDelivery, cancellationToken);

        var savedDelivery = await repository.GetDeliveryAsync(businessId, userId, orderId, cancellationToken)
            ?? throw new InvalidOperationException($"La entrega local '{deliveryId}' no se pudo volver a consultar.");
        return new UberDeliveryCreation(savedDelivery, AlreadyExisted: false);
    }

    public Task<UberDelivery?> GetDeliveryAsync(
        Guid businessId, Guid userId, Guid orderId, CancellationToken cancellationToken) =>
        repository.GetDeliveryAsync(businessId, userId, orderId, cancellationToken);

    public async Task<UberWebhookResult> ApplyWebhookAsync(
        UberWebhookEvent webhookEvent, CancellationToken cancellationToken)
    {
        var rawResult = await repository.ApplyWebhookAsync(webhookEvent, cancellationToken);
        using var document = JsonDocument.Parse(rawResult);
        var root = document.RootElement;
        var deliveryId = root.TryGetProperty("delivery_id", out var id)
            && id.ValueKind == JsonValueKind.String
                ? id.GetGuid()
                : (Guid?)null;
        var status = root.TryGetProperty("status", out var statusElement)
            && statusElement.ValueKind == JsonValueKind.String
                ? statusElement.GetString()
                : null;

        return new UberWebhookResult(
            root.GetProperty("result").GetString()!,
            deliveryId,
            status);
    }

    private static void ValidateDeliveryOrder(UberOrderForDelivery order)
    {
        if (!string.Equals(order.Kind, "delivery", StringComparison.OrdinalIgnoreCase))
            throw new UberDirectValidationException("Uber Direct solo se puede solicitar para pedidos delivery.");
        if (order.DropoffAddress is null)
            throw new UberDirectValidationException("El pedido no tiene dirección de entrega.");
        ValidateAddress(order.DropoffAddress, "dropoffAddress");
    }

    private static void ValidateAddress(UberAddress address, string name)
    {
        if (string.IsNullOrWhiteSpace(address.Street)
            || string.IsNullOrWhiteSpace(address.City)
            || string.IsNullOrWhiteSpace(address.State)
            || string.IsNullOrWhiteSpace(address.ZipCode)
            || string.IsNullOrWhiteSpace(address.Country))
            throw new UberDirectValidationException($"{name} debe incluir calle, ciudad, estado, código postal y país.");

        if (address.Latitude is < -90 or > 90 || address.Longitude is < -180 or > 180)
            throw new UberDirectValidationException($"{name} tiene coordenadas fuera de rango.");
    }

    private static void ValidateManifest(IReadOnlyList<UberManifestItem> items)
    {
        if (items.Count is 0 or > 100)
            throw new UberDirectValidationException("manifestItems debe contener entre 1 y 100 artículos.");

        if (items.Any(item => string.IsNullOrWhiteSpace(item.Name)
            || item.Name.Length > 160
            || item.Quantity is < 1 or > 1_000
            || item.Weight is <= 0
            || item.Dimensions is { Length: <= 0 }
            || item.Dimensions is { Height: <= 0 }
            || item.Dimensions is { Depth: <= 0 }))
            throw new UberDirectValidationException("Hay artículos de manifiesto con datos inválidos.");
    }

    private static bool IsActive(string status) =>
        status is not ("cancelled" or "returned" or "failed");
}
