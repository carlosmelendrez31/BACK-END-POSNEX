using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Posnex.Api.Contracts.CustomerOrders;
using Posnex.Api.Infrastructure;
using Posnex.BLL.Notifications;
using Posnex.Entities;

namespace Posnex.Api.Controllers;

/// <summary>Dispositivos que reciben avisos de pedidos nuevos.</summary>
[ApiController]
[Authorize]
[Route("api/v1/push")]
public sealed class PushController(
    IPushSubscriptionService subscriptions, IOptions<PushOptions> options) : ControllerBase
{
    /// <summary>Llave pública que necesita el navegador para suscribirse. Es nula si el servidor no la tiene configurada.</summary>
    [HttpGet("web-key")]
    [AllowAnonymous]
    public ActionResult<WebPushKeyResponse> GetWebKey() =>
        Ok(new WebPushKeyResponse(options.Value.WebPushEnabled ? options.Value.WebPushPublicKey : null));

    [HttpPost("devices")]
    public async Task<IActionResult> RegisterDevice(RegisterDeviceRequest request, CancellationToken cancellationToken) =>
        await RegisterAsync(new RegisterPushCommand(
            PushChannel.Firebase, request.Token ?? string.Empty, null, null), cancellationToken);

    [HttpPost("browsers")]
    public async Task<IActionResult> RegisterBrowser(RegisterWebPushRequest request, CancellationToken cancellationToken) =>
        await RegisterAsync(new RegisterPushCommand(
            PushChannel.Web, request.Endpoint ?? string.Empty, request.Keys?.P256dh, request.Keys?.Auth), cancellationToken);

    /// <summary>Deja de enviar avisos a este dispositivo, por ejemplo al cerrar sesión.</summary>
    [HttpPost("unregister")]
    public async Task<IActionResult> Unregister(UnregisterPushRequest request, CancellationToken cancellationToken)
    {
        if (GetUserId() is not { } userId) return Unauthorized();
        await subscriptions.UnregisterUserAsync(userId, request.Endpoint, cancellationToken);
        return NoContent();
    }

    private async Task<IActionResult> RegisterAsync(RegisterPushCommand command, CancellationToken cancellationToken)
    {
        if (GetUserId() is not { } userId) return Unauthorized();
        await subscriptions.RegisterUserAsync(userId, command, cancellationToken);
        return NoContent();
    }

    private Guid? GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
