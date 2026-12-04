using Posnex.Entities;

namespace Posnex.BLL.CustomerOrders;

public sealed record GuestOrderItemCommand(Guid ProductId, int Quantity);

public sealed record CreateGuestOrderCommand(
    Guid ClientRequestId, string CustomerName, string CustomerPhone, DeliveryAddress Address,
    string? Note, IReadOnlyList<GuestOrderItemCommand> Items);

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
    Task<Order> CreateAsync(Guid businessId, CreateGuestOrderCommand command, CancellationToken cancellationToken);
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
}
