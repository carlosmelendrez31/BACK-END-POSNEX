
using Posnex.Entities;

namespace Posnex.BLL.Restaurant;

public sealed record CreateWaiterCommand(
    string Name,
    string? Phone);

public sealed record UpdateWaiterCommand(
    string Name,
    string? Phone,
    bool IsActive);

public sealed record CreateRestaurantOrderItemCommand(
    Guid ProductId,
    int Quantity);

public sealed record CreateRestaurantOrderCommand(
    Guid ClientRequestId,
    string TableName,
    Guid WaiterId,
    string? KitchenNote,
    decimal Discount,
    IReadOnlyList<CreateRestaurantOrderItemCommand> Items);

public sealed record CreateRestaurantPaymentCommand(
    string Method,
    decimal Amount,
    string? Reference);

public sealed record CheckoutRestaurantOrderCommand(
    IReadOnlyList<CreateRestaurantPaymentCommand> Payments);

public sealed record RestaurantMenuItemResponse(
    Guid Id,
    Guid BusinessId,
    Guid CategoryId,
    string Category,
    string Name,
    decimal Price,
    int Stock,
    bool TrackStock,
    bool Available,
    string? ImageUrl);

public sealed record WaiterResponse(
    Guid Id,
    Guid BusinessId,
    string Name,
    string? Phone,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record RestaurantOrderItemResponse(
    Guid ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record RestaurantPaymentResponse(
    string Method,
    decimal Amount,
    string? Reference);

public sealed record RestaurantOrderResponse(
    Guid Id,
    Guid BusinessId,
    Guid ClientRequestId,
    string Folio,
    string TableName,
    Guid? WaiterId,
    string? WaiterName,
    string? KitchenNote,
    string Status,
    decimal Subtotal,
    decimal Discount,
    decimal Total,
    DateTimeOffset CreatedAt,
    IReadOnlyList<RestaurantOrderItemResponse> Items,
    IReadOnlyList<RestaurantPaymentResponse> Payments);

public interface IRestaurantRepository
{
    Task<IReadOnlyList<RestaurantMenuItemResponse>> GetMenuAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<WaiterResponse>> GetWaitersAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<WaiterResponse> CreateWaiterAsync(
        Guid businessId,
        Guid userId,
        CreateWaiterCommand command,
        CancellationToken cancellationToken);

    Task<WaiterResponse> UpdateWaiterAsync(
        Guid businessId,
        Guid userId,
        Guid waiterId,
        UpdateWaiterCommand command,
        CancellationToken cancellationToken);

    Task DeleteWaiterAsync(
        Guid businessId,
        Guid userId,
        Guid waiterId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<RestaurantOrderResponse>> GetOrdersAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<RestaurantOrderResponse> CreateOrderAsync(
        Guid businessId,
        Guid userId,
        CreateRestaurantOrderCommand command,
        CancellationToken cancellationToken);

    Task<RestaurantOrderResponse> ChangeOrderStatusAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        string status,
        CancellationToken cancellationToken);

    Task<RestaurantOrderResponse> CheckoutAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        CheckoutRestaurantOrderCommand command,
        CancellationToken cancellationToken);
}

public interface IRestaurantService
{
    Task<IReadOnlyList<RestaurantMenuItemResponse>> GetMenuAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<WaiterResponse>> GetWaitersAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<WaiterResponse> CreateWaiterAsync(
        Guid businessId,
        Guid userId,
        CreateWaiterCommand command,
        CancellationToken cancellationToken);

    Task<WaiterResponse> UpdateWaiterAsync(
        Guid businessId,
        Guid userId,
        Guid waiterId,
        UpdateWaiterCommand command,
        CancellationToken cancellationToken);

    Task DeleteWaiterAsync(
        Guid businessId,
        Guid userId,
        Guid waiterId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<RestaurantOrderResponse>> GetOrdersAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<RestaurantOrderResponse> CreateOrderAsync(
        Guid businessId,
        Guid userId,
        CreateRestaurantOrderCommand command,
        CancellationToken cancellationToken);

    Task<RestaurantOrderResponse> ChangeOrderStatusAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        string status,
        CancellationToken cancellationToken);

    Task<RestaurantOrderResponse> CheckoutAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        CheckoutRestaurantOrderCommand command,
        CancellationToken cancellationToken);
}
