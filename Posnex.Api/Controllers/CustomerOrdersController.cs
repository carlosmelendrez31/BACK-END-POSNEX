using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Posnex.Api.Contracts.CustomerOrders;
using Posnex.Api.Infrastructure;
using Posnex.BLL.CustomerOrders;
using Posnex.Entities;

namespace Posnex.Api.Controllers;

/// <summary>Link para pedir y pedidos de invitados, vistos por el dueño del negocio.</summary>
[ApiController]
[Authorize]
[Route("api/v1/businesses/{businessId:guid}")]
public sealed class CustomerOrdersController(
    ICustomerOrderService service, IOptions<PushOptions> options) : ControllerBase
{
    [HttpGet("order-link")]
    public async Task<ActionResult<OrderLinkResponse>> GetLink(Guid businessId, CancellationToken cancellationToken)
    {
        if (GetUserId() is not { } userId) return Unauthorized();
        return Ok(ToLink(await service.GetLinkCodeAsync(businessId, userId, cancellationToken)));
    }

    /// <summary>Genera un link nuevo. El anterior deja de funcionar.</summary>
    [HttpPost("order-link")]
    public async Task<ActionResult<OrderLinkResponse>> CreateLink(Guid businessId, CancellationToken cancellationToken)
    {
        if (GetUserId() is not { } userId) return Unauthorized();
        return Ok(ToLink(await service.CreateLinkCodeAsync(businessId, userId, cancellationToken)));
    }

    /// <summary>Desactiva el link: el negocio deja de recibir pedidos de invitados.</summary>
    [HttpDelete("order-link")]
    public async Task<IActionResult> DeleteLink(Guid businessId, CancellationToken cancellationToken)
    {
        if (GetUserId() is not { } userId) return Unauthorized();
        await service.DeleteLinkCodeAsync(businessId, userId, cancellationToken);
        return NoContent();
    }

    [HttpGet("customer-orders")]
    public async Task<ActionResult<IReadOnlyList<CustomerOrderResponse>>> List(
        Guid businessId, CancellationToken cancellationToken)
    {
        if (GetUserId() is not { } userId) return Unauthorized();
        var orders = await service.ListAsync(businessId, userId, cancellationToken);
        return Ok(orders.Select(CustomerOrderResponse.From).ToArray());
    }

    [HttpGet("customer-orders/{orderId:guid}")]
    public async Task<ActionResult<CustomerOrderResponse>> Get(
        Guid businessId, Guid orderId, CancellationToken cancellationToken) =>
        GetUserId() is { } userId
            ? ToResult(await service.GetAsync(businessId, orderId, userId, cancellationToken))
            : Unauthorized();

    /// <summary>Acepta el pedido y descuenta las existencias. Desde ese momento corre la entrega simulada.</summary>
    [HttpPost("customer-orders/{orderId:guid}/accept")]
    public async Task<ActionResult<CustomerOrderResponse>> Accept(
        Guid businessId, Guid orderId, CancellationToken cancellationToken) =>
        GetUserId() is { } userId
            ? ToResult(await service.AcceptAsync(businessId, orderId, userId, cancellationToken))
            : Unauthorized();

    /// <summary>Rechaza un pedido pendiente o cancela uno aceptado y devuelve sus existencias.</summary>
    [HttpPost("customer-orders/{orderId:guid}/cancel")]
    public async Task<ActionResult<CustomerOrderResponse>> Cancel(
        Guid businessId, Guid orderId, CancellationToken cancellationToken) =>
        GetUserId() is { } userId
            ? ToResult(await service.CancelAsync(businessId, orderId, userId, cancellationToken))
            : Unauthorized();

    /// <summary>Marca el pedido como entregado y registra su pago en efectivo.</summary>
    [HttpPost("customer-orders/{orderId:guid}/complete")]
    public async Task<ActionResult<CustomerOrderResponse>> Complete(
        Guid businessId, Guid orderId, CancellationToken cancellationToken) =>
        GetUserId() is { } userId
            ? ToResult(await service.CompleteAsync(businessId, orderId, userId, cancellationToken))
            : Unauthorized();

    private ActionResult<CustomerOrderResponse> ToResult(Order? order) =>
        order is null ? NotFound() : Ok(CustomerOrderResponse.From(order));

    private OrderLinkResponse ToLink(string? code) => new(code,
        code is null || string.IsNullOrWhiteSpace(options.Value.PublicWebUrl)
            ? null
            : $"{options.Value.PublicWebUrl.TrimEnd('/')}/menu/{code}");

    private Guid? GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
