using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Posnex.Api.Contracts.CustomerOrders;
using Posnex.BLL.CustomerOrders;
using Posnex.BLL.Notifications;
using Posnex.Entities;

namespace Posnex.Api.Controllers;

/// <summary>
/// Rutas sin cuenta para el cliente invitado. El menú solo se abre con el código del link
/// y cada pedido solo con su llave. No exponen costos, existencias exactas ni otros pedidos.
/// </summary>
[ApiController]
[AllowAnonymous]
[EnableRateLimiting("guest")]
[Route("api/v1/public")]
public sealed class PublicOrdersController(
    ICustomerOrderService orders, IPushSubscriptionService subscriptions) : ControllerBase
{
    [HttpGet("menus/{code}")]
    public async Task<ActionResult<PublicMenuResponse>> GetMenu(string code, CancellationToken cancellationToken) =>
        Ok(PublicMenuResponse.From(await orders.GetMenuAsync(code, cancellationToken)));

    [HttpPost("menus/{code}/orders")]
    [EnableRateLimiting("guest-order")]
    public async Task<ActionResult<GuestOrderResponse>> Create(
        string code, CreateGuestOrderRequest request, CancellationToken cancellationToken)
    {
        var order = GuestOrderResponse.From(await orders.CreateAsync(code, request.ToCommand(), cancellationToken));
        return CreatedAtAction(nameof(Track), new { token = order.TrackingToken }, order);
    }

    [HttpGet("orders/{token:guid}")]
    public async Task<ActionResult<GuestOrderResponse>> Track(Guid token, CancellationToken cancellationToken) =>
        Ok(GuestOrderResponse.From(await orders.TrackAsync(token, cancellationToken)));

    [HttpPost("orders/{token:guid}/push")]
    public async Task<IActionResult> Subscribe(
        Guid token, RegisterWebPushRequest request, CancellationToken cancellationToken)
    {
        await subscriptions.RegisterGuestAsync(token, new RegisterPushCommand(
            PushChannel.Web, request.Endpoint ?? string.Empty, request.Keys?.P256dh, request.Keys?.Auth), cancellationToken);
        return NoContent();
    }
}
