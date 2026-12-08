
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Posnex.Api.Contracts.Restaurant;
using Posnex.BLL.Restaurant;

namespace Posnex.Api.Controllers.Restaurant;

[ApiController]
[Authorize]
[Route("api/v1/businesses/{businessId:guid}/restaurant")]
public sealed class RestaurantController(
    IRestaurantService restaurantService) : ControllerBase
{
    [HttpGet("menu")]
    public async Task<IActionResult> GetMenu(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await restaurantService.GetMenuAsync(
            businessId, userId, cancellationToken);

        return Ok(result);
    }

    [HttpGet("waiters")]
    public async Task<IActionResult> GetWaiters(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await restaurantService.GetWaitersAsync(
            businessId, userId, cancellationToken);

        return Ok(result);
    }

    [HttpPost("waiters")]
    public async Task<IActionResult> CreateWaiter(
        Guid businessId,
        [FromBody] CreateWaiterRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await restaurantService.CreateWaiterAsync(
            businessId,
            userId,
            request.ToCommand(),
            cancellationToken);

        return Ok(result);
    }

    [HttpPut("waiters/{waiterId:guid}")]
    public async Task<IActionResult> UpdateWaiter(
        Guid businessId,
        Guid waiterId,
        [FromBody] UpdateWaiterRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await restaurantService.UpdateWaiterAsync(
            businessId,
            userId,
            waiterId,
            request.ToCommand(),
            cancellationToken);

        return Ok(result);
    }

    [HttpDelete("waiters/{waiterId:guid}")]
    public async Task<IActionResult> DeleteWaiter(
        Guid businessId,
        Guid waiterId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        await restaurantService.DeleteWaiterAsync(
            businessId, userId, waiterId, cancellationToken);

        return NoContent();
    }

    [HttpGet("orders")]
    public async Task<IActionResult> GetOrders(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await restaurantService.GetOrdersAsync(
            businessId, userId, cancellationToken);

        return Ok(result);
    }

    [HttpPost("orders")]
    public async Task<IActionResult> CreateOrder(
        Guid businessId,
        [FromBody] CreateRestaurantOrderRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await restaurantService.CreateOrderAsync(
            businessId,
            userId,
            request.ToCommand(),
            cancellationToken);

        return Ok(result);
    }

    [HttpPatch("orders/{orderId:guid}/status")]
    public async Task<IActionResult> ChangeOrderStatus(
        Guid businessId,
        Guid orderId,
        [FromBody] ChangeRestaurantOrderStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await restaurantService.ChangeOrderStatusAsync(
            businessId,
            userId,
            orderId,
            request.Status,
            cancellationToken);

        return Ok(result);
    }

    [HttpPut("orders/{orderId:guid}")]
    public async Task<IActionResult> UpdateOrder(
        Guid businessId,
        Guid orderId,
        [FromBody] UpdateRestaurantOrderRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        return Ok(await restaurantService.UpdateOrderAsync(
            businessId, userId, orderId, request.ToCommand(), cancellationToken));
    }

    [HttpPost("orders/{orderId:guid}/checkout")]
    public async Task<IActionResult> Checkout(
        Guid businessId,
        Guid orderId,
        [FromBody] CheckoutRestaurantOrderRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await restaurantService.CheckoutAsync(
            businessId,
            userId,
            orderId,
            request.ToCommand(),
            cancellationToken);

        return Ok(result);
    }

    /// <summary>Si el mesero puede cobrar en la mesa o todo se cobra en caja.</summary>
    [HttpGet("settings")]
    public async Task<IActionResult> GetSettings(Guid businessId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        return Ok(await restaurantService.GetSettingsAsync(businessId, userId, cancellationToken));
    }

    [HttpPut("settings")]
    public async Task<IActionResult> UpdateSettings(
        Guid businessId,
        [FromBody] RestaurantSettings request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();
        return Ok(await restaurantService.UpdateSettingsAsync(businessId, userId, request, cancellationToken));
    }

    private bool TryGetUserId(out Guid userId)
    {
        var value =
            User.FindFirstValue(ClaimTypes.NameIdentifier) ??
            User.FindFirstValue("sub");

        return Guid.TryParse(value, out userId);
    }
}
