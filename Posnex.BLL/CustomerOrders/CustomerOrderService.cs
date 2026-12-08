using System.Globalization;
using System.Security.Cryptography;
using Posnex.BLL.Catalog;
using Posnex.BLL.Notifications;
using Posnex.BLL.Observability;
using Posnex.Entities;

namespace Posnex.BLL.CustomerOrders;

public sealed class CustomerOrderService(ICustomerOrderRepository repository, INotificationPublisher notifications)
    : ICustomerOrderService
{
    private const int MaximumItems = 30;
    private const int MaximumQuantity = 20;
    private const int LinkCodeLength = 12;
    // Sin caracteres que se confunden al dictar o escribir el código (0, o, 1, l, i).
    private const string LinkCodeAlphabet = "abcdefghjkmnpqrstuvwxyz23456789";

    public async Task<string?> GetLinkCodeAsync(Guid businessId, Guid userId, CancellationToken cancellationToken) =>
        (await GetOwnedAsync(businessId, userId, cancellationToken)).OrderLinkCode;

    /// <summary>Genera un código nuevo. Si ya había uno, el link anterior deja de funcionar.</summary>
    public async Task<string> CreateLinkCodeAsync(Guid businessId, Guid userId, CancellationToken cancellationToken)
    {
        var business = await GetOwnedAsync(businessId, userId, cancellationToken);
        var code = RandomNumberGenerator.GetString(LinkCodeAlphabet, LinkCodeLength);
        business.SetOrderLinkCode(code, DateTimeOffset.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
        return code;
    }

    public async Task DeleteLinkCodeAsync(Guid businessId, Guid userId, CancellationToken cancellationToken)
    {
        var business = await GetOwnedAsync(businessId, userId, cancellationToken);
        if (business.OrderLinkCode is null) return;
        business.SetOrderLinkCode(null, DateTimeOffset.UtcNow);
        await repository.SaveChangesAsync(cancellationToken);
    }

    public async Task<PublicMenu> GetMenuAsync(string code, CancellationToken cancellationToken)
    {
        var business = await GetByCodeAsync(code, cancellationToken);
        return new PublicMenu(business, await repository.ListMenuAsync(business.Id, MaximumQuantity, cancellationToken));
    }

    public async Task<GuestOrder> CreateAsync(
        string code, CreateGuestOrderCommand command, CancellationToken cancellationToken)
    {
        using var activity = PosnexTelemetry.Source.StartActivity("pedido.crear");
        var business = await GetByCodeAsync(code, cancellationToken);
        activity?.SetTag("posnex.negocio.id", business.Id);
        var normalized = Normalize(command);
        var existing = await repository.GetByClientRequestIdAsync(business.Id, command.ClientRequestId, cancellationToken);
        var transferTo = normalized.PaymentMethod == OnlinePayment.Transfer
            ? (business.AcceptsTransfers ? business.TransferAccount : null)
                ?? throw new CatalogValidationException("Este negocio ya no recibe transferencias. Elige otra forma de pago.")
            : null;
        var pickupAddress = normalized.Fulfillment == Fulfillment.Pickup
            ? (business.AcceptsPickup ? business.PickupAddress : null)
                ?? throw new CatalogValidationException("Este negocio no tiene servicio para pasar a recoger. Elige envío a domicilio.")
            : null;
        var order = existing ?? await repository.CreateAsync(business.Id, normalized, transferTo, pickupAddress, cancellationToken);
        EnsureSameRequest(order, normalized);

        var result = existing is null ? "nuevo" : "reintento";
        activity?.SetTag("posnex.pedido.id", order.Id);
        activity?.SetTag("posnex.pedido.resultado", result);
        activity?.SetTag("posnex.pedido.productos", order.Items.Count);
        PosnexTelemetry.GuestOrders.Add(1, new KeyValuePair<string, object?>("resultado", result));

        if (existing is null)
        {
            var pieces = order.Items.Sum(item => item.Quantity);
            notifications.Publish(new PushNotification(business.Id, null, $"Nuevo pedido en {business.Name}",
                string.Create(CultureInfo.InvariantCulture,
                    $"{pieces} {(pieces == 1 ? "producto" : "productos")} · ${order.Total:N2}{(order.Fulfillment == Fulfillment.Pickup ? " · pasa a recoger" : "")}. Toca para revisarlo."),
                "/customer-orders",
                new Dictionary<string, string>
                {
                    ["businessId"] = business.Id.ToString(),
                    ["orderId"] = order.Id.ToString()
                }));
        }
        return new GuestOrder(order, business.Name, SimulatedDelivery.For(order, DateTimeOffset.UtcNow));
    }

    public async Task<GuestOrder> TrackAsync(Guid guestToken, CancellationToken cancellationToken)
    {
        var (order, businessName) = await repository.GetByGuestTokenAsync(guestToken, cancellationToken)
            ?? throw new PosnexResourceNotFoundException("No se encontró el pedido.");
        return new GuestOrder(order, businessName, SimulatedDelivery.For(order, DateTimeOffset.UtcNow));
    }

    public async Task<IReadOnlyList<Order>> ListAsync(Guid businessId, Guid userId, CancellationToken cancellationToken)
    {
        await GetOwnedAsync(businessId, userId, cancellationToken);
        return await repository.ListAsync(businessId, cancellationToken);
    }

    public async Task<Order?> GetAsync(Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken)
    {
        await GetOwnedAsync(businessId, userId, cancellationToken);
        return await repository.GetAsync(businessId, orderId, cancellationToken);
    }

    public async Task<Order?> AcceptAsync(Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken)
    {
        var business = await GetOwnedAsync(businessId, userId, cancellationToken);
        return NotifyGuest(business, await repository.AcceptAsync(businessId, orderId, userId, cancellationToken),
            "Tu pedido fue aceptado", "ya lo está preparando.");
    }

    public async Task<Order?> CancelAsync(Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken)
    {
        var business = await GetOwnedAsync(businessId, userId, cancellationToken);
        return NotifyGuest(business, await repository.CancelAsync(businessId, orderId, userId, cancellationToken),
            "Tu pedido no se realizará", "no pudo atenderlo.");
    }

    public async Task<Order?> CompleteAsync(Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken)
    {
        var business = await GetOwnedAsync(businessId, userId, cancellationToken);
        return NotifyGuest(business, await repository.CompleteAsync(businessId, orderId, cancellationToken),
            "Pedido entregado", "marcó tu pedido como entregado.");
    }

    public Task<Business> GetPaymentSettingsAsync(Guid businessId, Guid userId, CancellationToken cancellationToken) =>
        GetOwnedAsync(businessId, userId, cancellationToken);

    public async Task<Business> UpdatePaymentSettingsAsync(
        Guid businessId, Guid userId, UpdatePaymentSettingsCommand command, CancellationToken cancellationToken)
    {
        var business = await GetOwnedAsync(businessId, userId, cancellationToken);
        var clabe = new string((command.Clabe ?? string.Empty).Where(character => !char.IsWhiteSpace(character)).ToArray());
        var bank = Optional(command.Bank, "Banco", 60);
        var holder = Optional(command.Holder, "Titular", 120);
        TransferAccount? account = null;
        if (clabe.Length > 0 || bank is not null || holder is not null)
        {
            if (clabe.Length == 0 || bank is null || holder is null)
                throw new CatalogValidationException("Escribe la CLABE, el banco y el titular de la cuenta.");
            if (!TransferAccount.IsValidClabe(clabe))
                throw new CatalogValidationException("La CLABE debe tener 18 dígitos. Revísala: no coincide su dígito de control.");
            account = new TransferAccount(clabe, bank, holder);
        }
        if (command.AcceptsTransfers && account is null)
            throw new CatalogValidationException("Para aceptar transferencias escribe la CLABE, el banco y el titular.");
        var now = DateTimeOffset.UtcNow;
        business.UpdateTransferSettings(command.AcceptsTransfers, account, now);
        if (command.AcceptsPickup is { } acceptsPickup)
        {
            var pickupAddress = Optional(command.PickupAddress, "Dirección para recoger", 250);
            if (acceptsPickup && pickupAddress is null)
                throw new CatalogValidationException("Para que pasen a recoger escribe la dirección del negocio.");
            business.UpdatePickupSettings(acceptsPickup, pickupAddress, now);
        }
        await repository.SaveChangesAsync(cancellationToken);
        return business;
    }

    public async Task<GuestOrder> UploadReceiptAsync(Guid guestToken, byte[] content, CancellationToken cancellationToken)
    {
        if (content.Length == 0) throw new CatalogValidationException("Elige la foto o el PDF de tu comprobante.");
        if (content.Length > PaymentReceipt.MaximumBytes)
            throw new CatalogValidationException("El comprobante pesa más de 5 MB. Sube una captura de pantalla.");
        // El tipo se decide por el contenido, no por lo que diga el navegador.
        var contentType = DetectReceiptType(content)
            ?? throw new CatalogValidationException("Sube el comprobante como foto (JPG, PNG o WEBP) o como PDF.");

        var (order, businessName) = await repository.SaveReceiptAsync(guestToken, contentType, content, cancellationToken)
            ?? throw new PosnexResourceNotFoundException("No se encontró el pedido.");
        notifications.Publish(new PushNotification(order.BusinessId, null, "Comprobante de pago recibido",
            string.Create(CultureInfo.InvariantCulture, $"Revisa la transferencia de ${order.Total:N2} (ref. {order.PaymentReference})."),
            "/customer-orders",
            new Dictionary<string, string> { ["businessId"] = order.BusinessId.ToString(), ["orderId"] = order.Id.ToString() }));
        return new GuestOrder(order, businessName, SimulatedDelivery.For(order, DateTimeOffset.UtcNow));
    }

    public async Task<PaymentReceipt?> GetReceiptAsync(
        Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken)
    {
        await GetOwnedAsync(businessId, userId, cancellationToken);
        return await repository.GetReceiptAsync(businessId, orderId, cancellationToken);
    }

    public async Task<Order?> ConfirmTransferAsync(
        Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken)
    {
        var business = await GetOwnedAsync(businessId, userId, cancellationToken);
        return NotifyGuest(business, await repository.ConfirmTransferAsync(businessId, orderId, cancellationToken),
            "Pago confirmado", "confirmó tu transferencia.");
    }

    public async Task<Order?> RejectTransferAsync(
        Guid businessId, Guid orderId, Guid userId, string? reason, CancellationToken cancellationToken)
    {
        var text = Required(reason, "Motivo", 250);
        var business = await GetOwnedAsync(businessId, userId, cancellationToken);
        return NotifyGuest(business, await repository.RejectTransferAsync(businessId, orderId, text, cancellationToken),
            "Revisa tu comprobante", $"no pudo confirmar tu transferencia: {text}");
    }

    private static string? DetectReceiptType(byte[] content) => content switch
    {
        [0xFF, 0xD8, 0xFF, ..] => "image/jpeg",
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, ..] => "image/png",
        [0x52, 0x49, 0x46, 0x46, _, _, _, _, 0x57, 0x45, 0x42, 0x50, ..] => "image/webp",
        [0x25, 0x50, 0x44, 0x46, 0x2D, ..] => "application/pdf",
        _ => null
    };

    private Order? NotifyGuest(Business business, OrderChange? change, string title, string body)
    {
        if (change is { Changed: true, Order: var order })
            notifications.Publish(new PushNotification(null, order.Id, title, $"{business.Name} {body}",
                $"/pedido/{order.GuestToken}", new Dictionary<string, string>()));
        return change?.Order;
    }

    private async Task<Business> GetOwnedAsync(Guid businessId, Guid userId, CancellationToken cancellationToken) =>
        await repository.GetOwnedBusinessAsync(businessId, userId, cancellationToken)
            ?? throw new PosnexResourceNotFoundException("No se encontró el negocio.");

    private async Task<Business> GetByCodeAsync(string code, CancellationToken cancellationToken) =>
        (code.Length == LinkCodeLength ? await repository.GetBusinessByCodeAsync(code, cancellationToken) : null)
            ?? throw new PosnexResourceNotFoundException("Este link ya no está disponible. Pide uno nuevo al negocio.");

    private static CreateGuestOrderCommand Normalize(CreateGuestOrderCommand command)
    {
        if (command.ClientRequestId == Guid.Empty)
            throw new CatalogValidationException("El identificador de solicitud es obligatorio.");
        if (command.Items.Count is 0 or > MaximumItems)
            throw new CatalogValidationException($"El pedido debe tener entre 1 y {MaximumItems} productos.");
        if (command.Items.Select(item => item.ProductId).Distinct().Count() != command.Items.Count)
            throw new CatalogValidationException("No repitas productos en el pedido; suma sus cantidades.");
        if (command.Items.Any(item => item.Quantity is <= 0 or > MaximumQuantity))
            throw new CatalogValidationException($"Cada cantidad debe estar entre 1 y {MaximumQuantity}.");

        var phone = Required(command.CustomerPhone, "Teléfono", 32);
        if (phone.Any(character => !char.IsAsciiDigit(character) && !"+ ()-".Contains(character))
            || phone.Count(char.IsAsciiDigit) is < 10 or > 15)
            throw new CatalogValidationException("Escribe un teléfono de 10 dígitos.");

        if (command.Fulfillment is not (Fulfillment.Delivery or Fulfillment.Pickup))
            throw new CatalogValidationException("Elige si te lo envían o si pasas a recogerlo.");
        if (command.PaymentMethod is not (OnlinePayment.Cash or OnlinePayment.Transfer))
            throw new CatalogValidationException("Elige cómo vas a pagar: efectivo o transferencia.");

        var common = command with
        {
            CustomerName = Required(command.CustomerName, "Nombre", 120),
            CustomerPhone = phone,
            Note = Optional(command.Note, "Nota", 250)
        };
        // Quien pasa a recoger no da dirección.
        if (command.Fulfillment == Fulfillment.Pickup) return common with { Address = null };

        var address = command.Address ?? throw new CatalogValidationException("Escribe la dirección de entrega.");
        var zipCode = Required(address.ZipCode, "Código postal", 5);
        if (zipCode.Length != 5 || !zipCode.All(char.IsAsciiDigit))
            throw new CatalogValidationException("El código postal debe tener 5 dígitos.");
        if (address.Latitude is null != address.Longitude is null
            || address.Latitude is < -90 or > 90 || address.Longitude is < -180 or > 180)
            throw new CatalogValidationException("La ubicación del mapa no es válida.");

        return common with
        {
            Address = address with
            {
                Street = Required(address.Street, "Calle y número", 160),
                Neighborhood = Optional(address.Neighborhood, "Colonia", 120),
                City = Required(address.City, "Ciudad", 80),
                State = Required(address.State, "Estado", 80),
                ZipCode = zipCode,
                Country = "MX",
                Notes = Optional(address.Notes, "Referencias", 250)
            }
        };
    }

    private static string Required(string? value, string field, int maximumLength)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) throw new CatalogValidationException($"{field}: este dato es obligatorio.");
        return text.Length <= maximumLength
            ? text
            : throw new CatalogValidationException($"{field}: escribe hasta {maximumLength} caracteres.");
    }

    private static string? Optional(string? value, string field, int maximumLength) =>
        string.IsNullOrWhiteSpace(value) ? null : Required(value, field, maximumLength);

    /// <summary>Un reintento devuelve el pedido original; el mismo identificador con otros productos se rechaza.</summary>
    private static void EnsureSameRequest(Order order, CreateGuestOrderCommand command)
    {
        var saved = order.Items.Select(item => (item.ProductId, item.Quantity)).ToHashSet();
        if (order.GuestToken is null || order.PaymentMethod != command.PaymentMethod
            || order.Fulfillment != command.Fulfillment || !saved.SetEquals(command.Items.Select(item => (item.ProductId, item.Quantity))))
            throw new CatalogValidationException("El identificador del pedido ya se utilizó con otros datos.");
    }
}
