
using Posnex.Entities;

namespace Posnex.BLL.Restaurant;

/// <param name="Username">Con usuario y contraseña el mesero puede entrar a tomar comandas.</param>
public sealed record CreateWaiterCommand(
    string Name,
    string? Phone,
    string? Username = null,
    string? Password = null);

/// <param name="Password">Vacía conserva la contraseña actual.</param>
public sealed record UpdateWaiterCommand(
    string Name,
    string? Phone,
    bool IsActive,
    string? Username = null,
    string? Password = null);

/// <summary>Mesero que entró con su cuenta: solo ve el menú y sus comandas.</summary>
public sealed record WaiterSession(
    Guid WaiterId,
    Guid BusinessId,
    string WaiterName,
    string BusinessName,
    string? Username,
    bool CanCharge = false,
    TransferAccount? TransferTo = null);

/// <summary>Ajustes del restaurante: si el mesero puede cobrar o se cobra en caja.</summary>
public sealed record RestaurantSettings(bool WaitersCanCharge);

/// <summary>Cobro que hace el mesero: efectivo o transferencia, por el total de la comanda.</summary>
public sealed record WaiterCheckoutCommand(string Method, string? Reference);

public sealed record UpdateRestaurantOrderCommand(
    string TableName,
    string? KitchenNote,
    IReadOnlyList<CreateRestaurantOrderItemCommand> Items);

/// <summary>Cuentas de acceso de los meseros (usuario y contraseña).</summary>
public interface IWaiterAccountService
{
    Task<Guid> CreateAsync(string username, string password, CancellationToken cancellationToken);
    Task RenameAsync(Guid userId, string username, CancellationToken cancellationToken);
    Task SetPasswordAsync(Guid userId, string password, CancellationToken cancellationToken);
    /// <summary>Al desactivarlo la cuenta queda bloqueada y sus sesiones dejan de renovarse.</summary>
    Task SetActiveAsync(Guid userId, bool active, CancellationToken cancellationToken);
    Task DeleteAsync(Guid userId, CancellationToken cancellationToken);
}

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
    DateTimeOffset UpdatedAt,
    string? Username = null);

public sealed record RestaurantOrderItemResponse(
    Guid ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record RestaurantPaymentResponse(
    string Method,
    decimal Amount,
    string? Reference,
    bool ByWaiter = false);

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
    /// <summary>Solo el dueño o el personal del negocio, nunca un mesero.</summary>
    Task EnsureManagerAccessAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<RestaurantWaiter?> FindWaiterAsync(
        Guid businessId,
        Guid waiterId,
        CancellationToken cancellationToken);

    Task<WaiterSession?> GetWaiterSessionAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<RestaurantOrderResponse>> GetWaiterOrdersAsync(
        Guid businessId,
        Guid waiterId,
        DateTimeOffset since,
        CancellationToken cancellationToken);

    /// <param name="waiterId">Si lo pide un mesero, solo puede tocar sus propias comandas.</param>
    Task<RestaurantOrderResponse> UpdateOrderAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        UpdateRestaurantOrderCommand command,
        Guid? waiterId,
        CancellationToken cancellationToken);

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
        Guid? accountUserId,
        CancellationToken cancellationToken);

    Task<WaiterResponse> UpdateWaiterAsync(
        Guid businessId,
        Guid userId,
        Guid waiterId,
        UpdateWaiterCommand command,
        Guid? newAccountUserId,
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

    /// <param name="waiterId">Si lo pide un mesero: solo sus comandas, y solo marcar entregada o cancelar.</param>
    Task<RestaurantOrderResponse> ChangeOrderStatusAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        string status,
        Guid? waiterId,
        CancellationToken cancellationToken);

    Task<RestaurantOrderResponse> CheckoutAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        CheckoutRestaurantOrderCommand command,
        Guid? waiterId,
        CancellationToken cancellationToken);

    Task<RestaurantSettings> GetSettingsAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<RestaurantSettings> UpdateSettingsAsync(
        Guid businessId,
        Guid userId,
        RestaurantSettings settings,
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

    Task<RestaurantOrderResponse> UpdateOrderAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        UpdateRestaurantOrderCommand command,
        CancellationToken cancellationToken);

    Task<RestaurantSettings> GetSettingsAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);

    Task<RestaurantSettings> UpdateSettingsAsync(
        Guid businessId,
        Guid userId,
        RestaurantSettings settings,
        CancellationToken cancellationToken);
}

/// <summary>Lo que hace un mesero con su cuenta: ver el menú y manejar sus comandas.</summary>
public interface IWaiterService
{
    Task<WaiterSession> GetSessionAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<RestaurantMenuItemResponse>> GetMenuAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<RestaurantOrderResponse>> GetOrdersAsync(Guid userId, CancellationToken cancellationToken);
    Task<RestaurantOrderResponse> CreateOrderAsync(Guid userId, UpdateRestaurantOrderCommand command, Guid clientRequestId,
        CancellationToken cancellationToken);
    Task<RestaurantOrderResponse> UpdateOrderAsync(Guid userId, Guid orderId, UpdateRestaurantOrderCommand command,
        CancellationToken cancellationToken);
    Task<RestaurantOrderResponse> CancelOrderAsync(Guid userId, Guid orderId, CancellationToken cancellationToken);
    Task<RestaurantOrderResponse> MarkServedAsync(Guid userId, Guid orderId, CancellationToken cancellationToken);
    Task<RestaurantOrderResponse> CheckoutAsync(Guid userId, Guid orderId, WaiterCheckoutCommand command,
        CancellationToken cancellationToken);
}
