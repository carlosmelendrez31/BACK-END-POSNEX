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

    /// <summary>El cliente sube la foto o el PDF de su transferencia. Si ya había uno, lo reemplaza.</summary>
    [HttpPost("orders/{token:guid}/payment-receipt")]
    [EnableRateLimiting("guest-receipt")]
    [RequestSizeLimit(PaymentReceipt.MaximumBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = PaymentReceipt.MaximumBytes + 64 * 1024)]
    public async Task<ActionResult<GuestOrderResponse>> UploadReceipt(
        Guid token, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return ValidationProblem(detail: "Elige la foto o el PDF de tu comprobante.");
        if (file.Length > PaymentReceipt.MaximumBytes)
            return ValidationProblem(detail: "El comprobante pesa más de 5 MB. Sube una captura de pantalla.");
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);
        return Ok(GuestOrderResponse.From(await orders.UploadReceiptAsync(token, buffer.ToArray(), cancellationToken)));
    }

    [HttpPost("orders/{token:guid}/push")]
    public async Task<IActionResult> Subscribe(
        Guid token, RegisterWebPushRequest request, CancellationToken cancellationToken)
    {
        await subscriptions.RegisterGuestAsync(token, new RegisterPushCommand(
            PushChannel.Web, request.Endpoint ?? string.Empty, request.Keys?.P256dh, request.Keys?.Auth), cancellationToken);
        return NoContent();
    }
}
