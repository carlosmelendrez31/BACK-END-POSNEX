
using Posnex.BLL.Restaurant;

namespace Posnex.Api.Contracts.Restaurant;

public sealed record CreateWaiterRequest(
    string Name,
    string? Phone,
    string? Username = null,
    string? Password = null);

public sealed record UpdateWaiterRequest(
    string Name,
    string? Phone,
    bool IsActive,
    string? Username = null,
    string? Password = null);

public sealed record UpdateRestaurantOrderRequest(
    string? TableName,
    string? KitchenNote,
    IReadOnlyList<CreateRestaurantOrderItemRequest>? Items);

public sealed record CreateRestaurantOrderItemRequest(
    Guid ProductId,
    int Quantity);

public sealed record CreateRestaurantOrderRequest(
    Guid ClientRequestId,
    string TableName,
    Guid WaiterId,
    string? KitchenNote,
    decimal Discount,
    IReadOnlyList<CreateRestaurantOrderItemRequest> Items);

public sealed record ChangeRestaurantOrderStatusRequest(
    string Status);

public sealed record CreateRestaurantPaymentRequest(
    string Method,
    decimal Amount,
    string? Reference);

public sealed record CheckoutRestaurantOrderRequest(
    IReadOnlyList<CreateRestaurantPaymentRequest> Payments);

public static class RestaurantRequestMapping
{
    public static CreateWaiterCommand ToCommand(
        this CreateWaiterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new CreateWaiterCommand(
            request.Name,
            request.Phone,
            request.Username,
            request.Password);
    }

    public static UpdateWaiterCommand ToCommand(
        this UpdateWaiterRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new UpdateWaiterCommand(
            request.Name,
            request.Phone,
            request.IsActive,
            request.Username,
            request.Password);
    }

    public static UpdateRestaurantOrderCommand ToCommand(
        this UpdateRestaurantOrderRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new UpdateRestaurantOrderCommand(
            request.TableName ?? string.Empty,
            request.KitchenNote,
            request.Items?
                .Select(item => new CreateRestaurantOrderItemCommand(item.ProductId, item.Quantity))
                .ToList()
            ?? []);
    }

    public static CreateRestaurantOrderCommand ToCommand(
        this CreateRestaurantOrderRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new CreateRestaurantOrderCommand(
            request.ClientRequestId,
            request.TableName,
            request.WaiterId,
            request.KitchenNote,
            request.Discount,
            request.Items?
                .Select(item => new CreateRestaurantOrderItemCommand(
                    item.ProductId,
                    item.Quantity))
                .ToList()
            ?? []);
    }

    public static CheckoutRestaurantOrderCommand ToCommand(
        this CheckoutRestaurantOrderRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new CheckoutRestaurantOrderCommand(
            request.Payments?
                .Select(payment => new CreateRestaurantPaymentCommand(
                    payment.Method,
                    payment.Amount,
                    payment.Reference))
                .ToList()
            ?? []);
    }
}
