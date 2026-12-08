using Posnex.Entities;

namespace Posnex.BLL.CustomerOrders;

public sealed record GuestOrderItemCommand(Guid ProductId, int Quantity);

public sealed record CreateGuestOrderCommand(
    Guid ClientRequestId, string CustomerName, string CustomerPhone, DeliveryAddress? Address,
    string? Note, IReadOnlyList<GuestOrderItemCommand> Items, string PaymentMethod = OnlinePayment.Cash,
    string Fulfillment = Entities.Fulfillment.Delivery);

/// <summary>Datos de cobro del negocio. La CLABE, el banco y el titular pueden quedar guardados aunque se apaguen.</summary>
/// <param name="AcceptsPickup">Nulo en clientes anteriores: se conserva lo guardado.</param>
public sealed record UpdatePaymentSettingsCommand(bool AcceptsTransfers, string? Clabe, string? Bank, string? Holder,
    bool? AcceptsPickup = null, string? PickupAddress = null);

public sealed record PublicMenuProduct(
    Guid Id, string Name, string Brand, string Category, decimal Price, string? ImageUrl, int MaximumQuantity);

public sealed record PublicMenu(Business Business, IReadOnlyList<PublicMenuProduct> Products);

public sealed record GuestOrder(Order Order, string BusinessName, SimulatedDelivery? Delivery);

/// <param name="Changed">Es falso cuando se repite una acción ya aplicada; así no se avisa dos veces.</param>
public sealed record OrderChange(Order Order, bool Changed);

public interface ICustomerOrderRepository
{
    Task<Business?> GetOwnedBusinessAsync(Guid businessId, Guid userId, CancellationToken cancellationToken);
    Task<Business?> GetBusinessByCodeAsync(string code, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PublicMenuProduct>> ListMenuAsync(Guid businessId, int maximumQuantity, CancellationToken cancellationToken);
    Task<Order?> GetByClientRequestIdAsync(Guid businessId, Guid clientRequestId, CancellationToken cancellationToken);
    Task<(Order Order, string BusinessName)?> GetByGuestTokenAsync(Guid guestToken, CancellationToken cancellationToken);
    Task<Order> CreateAsync(Guid businessId, CreateGuestOrderCommand command, TransferAccount? transferTo,
        string? pickupAddress, CancellationToken cancellationToken);
    /// <summary>Guarda el comprobante y pasa el pago a revisión. Es nulo si la llave no corresponde a ningún pedido.</summary>
    Task<(Order Order, string BusinessName)?> SaveReceiptAsync(
        Guid guestToken, string contentType, byte[] content, CancellationToken cancellationToken);
    Task<PaymentReceipt?> GetReceiptAsync(Guid businessId, Guid orderId, CancellationToken cancellationToken);
    Task<OrderChange?> ConfirmTransferAsync(Guid businessId, Guid orderId, CancellationToken cancellationToken);
    Task<OrderChange?> RejectTransferAsync(Guid businessId, Guid orderId, string reason, CancellationToken cancellationToken);
    Task<IReadOnlyList<Order>> ListAsync(Guid businessId, CancellationToken cancellationToken);
    Task<Order?> GetAsync(Guid businessId, Guid orderId, CancellationToken cancellationToken);
    Task<OrderChange?> AcceptAsync(Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken);
    Task<OrderChange?> CancelAsync(Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken);
    Task<OrderChange?> CompleteAsync(Guid businessId, Guid orderId, CancellationToken cancellationToken);
}

public interface ICustomerOrderService
{
    Task<string?> GetLinkCodeAsync(Guid businessId, Guid userId, CancellationToken cancellationToken);
    Task<string> CreateLinkCodeAsync(Guid businessId, Guid userId, CancellationToken cancellationToken);
    Task DeleteLinkCodeAsync(Guid businessId, Guid userId, CancellationToken cancellationToken);
    Task<PublicMenu> GetMenuAsync(string code, CancellationToken cancellationToken);
    Task<GuestOrder> CreateAsync(string code, CreateGuestOrderCommand command, CancellationToken cancellationToken);
    Task<GuestOrder> TrackAsync(Guid guestToken, CancellationToken cancellationToken);
    Task<IReadOnlyList<Order>> ListAsync(Guid businessId, Guid userId, CancellationToken cancellationToken);
    Task<Order?> GetAsync(Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken);
    Task<Order?> AcceptAsync(Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken);
    Task<Order?> CancelAsync(Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken);
    Task<Order?> CompleteAsync(Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken);
    Task<Business> GetPaymentSettingsAsync(Guid businessId, Guid userId, CancellationToken cancellationToken);
    Task<Business> UpdatePaymentSettingsAsync(
        Guid businessId, Guid userId, UpdatePaymentSettingsCommand command, CancellationToken cancellationToken);
    Task<GuestOrder> UploadReceiptAsync(Guid guestToken, byte[] content, CancellationToken cancellationToken);
    Task<PaymentReceipt?> GetReceiptAsync(Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken);
    Task<Order?> ConfirmTransferAsync(Guid businessId, Guid orderId, Guid userId, CancellationToken cancellationToken);
    Task<Order?> RejectTransferAsync(
        Guid businessId, Guid orderId, Guid userId, string? reason, CancellationToken cancellationToken);
}
