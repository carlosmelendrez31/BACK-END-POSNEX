using Posnex.BLL.CustomerOrders;
using Posnex.Entities;

namespace Posnex.Api.Contracts.CustomerOrders;

/// <param name="Url">Dirección completa para compartir. Es nula si el servidor no tiene configurada la de la web.</param>
public sealed record OrderLinkResponse(string? Code, string? Url);

public sealed record GuestAddressRequest(
    string? Street, string? Neighborhood, string? City, string? State, string? ZipCode,
    double? Latitude, double? Longitude, string? References);

public sealed record GuestOrderItemRequest(Guid ProductId, int Quantity);

public sealed record CreateGuestOrderRequest(
    Guid ClientRequestId, string? CustomerName, string? CustomerPhone, GuestAddressRequest? Address,
    string? Note, IReadOnlyList<GuestOrderItemRequest>? Items, string? PaymentMethod = null, string? Fulfillment = null)
{
    public CreateGuestOrderCommand ToCommand() => new(
        ClientRequestId, CustomerName ?? string.Empty, CustomerPhone ?? string.Empty,
        Address is null ? null : new DeliveryAddress(Address.Street ?? string.Empty, Address.Neighborhood, Address.City ?? string.Empty,
            Address.State ?? string.Empty, Address.ZipCode ?? string.Empty, "MX",
            Address.Latitude, Address.Longitude, Address.References),
        Note, (Items ?? []).Select(item => new GuestOrderItemCommand(item.ProductId, item.Quantity)).ToArray(),
        // Las versiones anteriores de la web no mandan forma de pago: pagan en efectivo.
        string.IsNullOrWhiteSpace(PaymentMethod) ? OnlinePayment.Cash : PaymentMethod.Trim(),
        string.IsNullOrWhiteSpace(Fulfillment) ? Entities.Fulfillment.Delivery : Fulfillment.Trim());
}

public sealed record PublicMenuResponse(
    string BusinessName, string BusinessType, string PrimaryColor, string SecondaryColor, string? LogoUrl,
    IReadOnlyList<PublicMenuProduct> Products, IReadOnlyList<string> PaymentMethods,
    IReadOnlyList<string> FulfillmentMethods, string? PickupAddress)
{
    /// <summary>La CLABE no se muestra en el menú: solo la ve quien ya hizo su pedido.</summary>
    public static PublicMenuResponse From(PublicMenu menu) => new(
        menu.Business.Name, menu.Business.Type.ToString(), menu.Business.PrimaryColor, menu.Business.SecondaryColor,
        menu.Business.LogoUrl, menu.Products,
        menu.Business is { AcceptsTransfers: true, TransferAccount: not null }
            ? [OnlinePayment.Cash, OnlinePayment.Transfer]
            : [OnlinePayment.Cash],
        menu.Business is { AcceptsPickup: true, PickupAddress: not null }
            ? [Fulfillment.Delivery, Fulfillment.Pickup]
            : [Fulfillment.Delivery],
        menu.Business.AcceptsPickup ? menu.Business.PickupAddress : null);
}

public sealed record TransferAccountResponse(string Clabe, string Bank, string Holder)
{
    public static TransferAccountResponse? From(TransferAccount? account) =>
        account is null ? null : new(account.Clabe, account.Bank, account.Holder);
}

/// <param name="Status"><c>on_delivery</c>, <c>awaiting_proof</c>, <c>in_review</c>, <c>confirmed</c> o <c>rejected</c>.</param>
/// <param name="Reference">Texto para el concepto de la transferencia.</param>
public sealed record OrderPaymentResponse(
    string Method, string Status, string Reference, TransferAccountResponse? TransferTo,
    string? RejectionReason, DateTimeOffset? ReviewedAt)
{
    public static OrderPaymentResponse From(Order order) => new(
        order.PaymentMethod, order.PaymentStatus, order.PaymentReference, TransferAccountResponse.From(order.TransferAccount),
        order.PaymentRejectionReason, order.PaymentReviewedAt);
}

public sealed record PaymentSettingsResponse(
    bool AcceptsTransfers, TransferAccountResponse? TransferAccount, bool AcceptsPickup, string? PickupAddress)
{
    public static PaymentSettingsResponse From(Business business) => new(business.AcceptsTransfers,
        TransferAccountResponse.From(business.TransferAccount), business.AcceptsPickup, business.PickupAddress);
}

public sealed record UpdatePaymentSettingsRequest(
    bool AcceptsTransfers, string? Clabe, string? Bank, string? Holder, bool? AcceptsPickup = null, string? PickupAddress = null)
{
    public UpdatePaymentSettingsCommand ToCommand() => new(AcceptsTransfers, Clabe, Bank, Holder, AcceptsPickup, PickupAddress);
}

public sealed record RejectPaymentRequest(string? Reason);

public sealed record CustomerOrderItemResponse(
    Guid ProductId, string ProductName, int Quantity, decimal UnitPrice, decimal LineTotal)
{
    public static IReadOnlyList<CustomerOrderItemResponse> From(Order order) => order.Items
        .OrderBy(item => item.ProductName)
        .Select(item => new CustomerOrderItemResponse(
            item.ProductId, item.ProductName, item.Quantity, item.UnitPrice, item.LineTotal)).ToArray();
}

public sealed record CustomerAddressResponse(
    string Street, string? Neighborhood, string City, string State, string ZipCode,
    double? Latitude, double? Longitude, string? References)
{
    public static CustomerAddressResponse? From(DeliveryAddress? address) => address is null ? null : new(
        address.Street, address.Neighborhood, address.City, address.State, address.ZipCode,
        address.Latitude, address.Longitude, address.Notes);
}

/// <summary>Lo que ve el invitado con su llave. Su nombre y teléfono no se devuelven.</summary>
public sealed record GuestOrderResponse(
    Guid TrackingToken, string Folio, string BusinessName, string Status, decimal Total,
    CustomerAddressResponse? Address, SimulatedDelivery? SimulatedDelivery,
    IReadOnlyList<CustomerOrderItemResponse> Items, DateTimeOffset CreatedAt, OrderPaymentResponse Payment,
    string Fulfillment, string? PickupAddress)
{
    public static GuestOrderResponse From(GuestOrder value) => new(
        value.Order.GuestToken!.Value, value.Order.Folio, value.BusinessName, value.Order.Status, value.Order.Total,
        CustomerAddressResponse.From(value.Order.DropoffAddress), value.Delivery,
        CustomerOrderItemResponse.From(value.Order), value.Order.CreatedAt, OrderPaymentResponse.From(value.Order),
        value.Order.Fulfillment, value.Order.PickupAddress);
}

/// <summary>Lo que ve el negocio.</summary>
public sealed record CustomerOrderResponse(
    Guid Id, string Folio, string Status, decimal Total, string? CustomerName, string? CustomerPhone,
    CustomerAddressResponse? Address, string? Note, SimulatedDelivery? SimulatedDelivery,
    IReadOnlyList<CustomerOrderItemResponse> Items, DateTimeOffset CreatedAt, DateTimeOffset? AcceptedAt,
    OrderPaymentResponse Payment, string Fulfillment)
{
    public static CustomerOrderResponse From(Order order) => new(
        order.Id, order.Folio, order.Status, order.Total, order.CustomerName, order.CustomerPhone,
        CustomerAddressResponse.From(order.DropoffAddress), order.KitchenNote,
        SimulatedDelivery.For(order, DateTimeOffset.UtcNow),
        CustomerOrderItemResponse.From(order), order.CreatedAt, order.AcceptedAt, OrderPaymentResponse.From(order),
        order.Fulfillment);
}

public sealed record RegisterDeviceRequest(string? Token);

public sealed record WebPushKeysRequest(string? P256dh, string? Auth);

/// <summary>Misma forma que <c>PushSubscription.toJSON()</c> del navegador.</summary>
public sealed record RegisterWebPushRequest(string? Endpoint, WebPushKeysRequest? Keys);

/// <param name="Endpoint">Token de Firebase o dirección del navegador que se registró.</param>
public sealed record UnregisterPushRequest(string? Endpoint);

public sealed record WebPushKeyResponse(string? PublicKey);
