using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Posnex.Api.Infrastructure;
using Posnex.BLL.Restaurant;

namespace Posnex.Api.Controllers.Waiter;

/// <summary>Lo que usa el mesero desde su cuenta: el menú y sus comandas por mesa.</summary>
[ApiController]
[Authorize]
[AllowWaiter]
[Route("api/v1/waiter")]
public sealed class WaiterController(IWaiterService waiters) : ControllerBase
{
    [HttpGet("me")]
    public async Task<WaiterSession> Me(CancellationToken cancellationToken) =>
        await waiters.GetSessionAsync(UserId, cancellationToken);

    [HttpGet("menu")]
    public async Task<IReadOnlyList<RestaurantMenuItemResponse>> Menu(CancellationToken cancellationToken) =>
        await waiters.GetMenuAsync(UserId, cancellationToken);

    [HttpGet("orders")]
    public async Task<IReadOnlyList<RestaurantOrderResponse>> Orders(CancellationToken cancellationToken) =>
        await waiters.GetOrdersAsync(UserId, cancellationToken);

    [HttpPost("orders")]
    public async Task<RestaurantOrderResponse> Create(
        [FromBody] WaiterOrderRequest request, CancellationToken cancellationToken) =>
        await waiters.CreateOrderAsync(UserId, request.ToCommand(), request.ClientRequestId ?? Guid.Empty, cancellationToken);

    [HttpPut("orders/{orderId:guid}")]
    public async Task<RestaurantOrderResponse> Update(
        Guid orderId, [FromBody] WaiterOrderRequest request, CancellationToken cancellationToken) =>
        await waiters.UpdateOrderAsync(UserId, orderId, request.ToCommand(), cancellationToken);

    [HttpPost("orders/{orderId:guid}/cancel")]
    public async Task<RestaurantOrderResponse> Cancel(Guid orderId, CancellationToken cancellationToken) =>
        await waiters.CancelOrderAsync(UserId, orderId, cancellationToken);

    [HttpPost("orders/{orderId:guid}/served")]
    public async Task<RestaurantOrderResponse> Served(Guid orderId, CancellationToken cancellationToken) =>
        await waiters.MarkServedAsync(UserId, orderId, cancellationToken);

    /// <summary>El mesero cobra la comanda (si el restaurante lo permite).</summary>
    [HttpPost("orders/{orderId:guid}/checkout")]
    public async Task<RestaurantOrderResponse> Checkout(Guid orderId, [FromBody] WaiterCheckoutCommand request,
        CancellationToken cancellationToken) =>
        await waiters.CheckoutAsync(UserId, orderId, request, cancellationToken);

    private Guid UserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
}

public sealed record WaiterOrderItemRequest(Guid ProductId, int Quantity);

public sealed record WaiterOrderRequest(
    Guid? ClientRequestId, string? TableName, string? KitchenNote, IReadOnlyList<WaiterOrderItemRequest>? Items)
{
    public UpdateRestaurantOrderCommand ToCommand() => new(
        TableName ?? string.Empty, KitchenNote,
        Items?.Select(item => new CreateRestaurantOrderItemCommand(item.ProductId, item.Quantity)).ToList() ?? []);
}
