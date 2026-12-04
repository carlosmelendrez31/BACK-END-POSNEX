using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Posnex.Api.Contracts.Sync;
using Posnex.BLL.Common;
using Posnex.BLL.Sync;
using Posnex.Entities;

namespace Posnex.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/businesses/{businessId:guid}/sync")]
public sealed class SyncController(ISyncService syncService) : ControllerBase
{
    /// <summary>
    /// Sube la cola de ventas/pedidos capturados offline. Responde 200 con un resultado por pedido
    /// (created | duplicate | conflict | rejected) en el mismo orden en que se enviaron.
    /// </summary>
    [HttpPost("orders")]
    [ProducesResponseType(typeof(IReadOnlyList<SyncOrderResultResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<SyncOrderResultResponse>>> SyncOrders(
        Guid businessId,
        SyncOrdersRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        if (request.Orders is null || request.Orders.Count == 0)
            return BadRequest(new ProblemDetails { Title = "Envía al menos un pedido." });

        var commands = new List<SyncOrderCommand>(request.Orders.Count);
        foreach (var order in request.Orders)
        {
            if (!Enum.TryParse<OrderKind>(order.Kind ?? nameof(OrderKind.Sale), ignoreCase: true, out var kind)
                || !Enum.IsDefined(kind))
                return BadRequest(new ProblemDetails { Title = "El tipo debe ser sale o delivery." });

            commands.Add(new SyncOrderCommand(
                order.ClientRequestId,
                kind,
                order.CapturedAt ?? DateTimeOffset.UtcNow,
                order.CustomerName?.Trim(),
                order.CustomerPhone?.Trim(),
                order.DropoffAddress is null ? null : new SyncAddress(
                    order.DropoffAddress.Street?.Trim() ?? string.Empty,
                    order.DropoffAddress.City?.Trim() ?? string.Empty,
                    order.DropoffAddress.State?.Trim() ?? string.Empty,
                    order.DropoffAddress.ZipCode?.Trim() ?? string.Empty,
                    order.DropoffAddress.Country?.Trim() ?? string.Empty,
                    order.DropoffAddress.Latitude,
                    order.DropoffAddress.Longitude,
                    order.DropoffAddress.Notes?.Trim()),
                (order.Items ?? []).Select(i => new SyncOrderItemCommand(i.ProductId, i.Quantity, i.UnitPrice)).ToArray(),
                order.CashPayment is { } cash ? new SyncCashPayment(cash.Amount, cash.Discount) : null));
        }

        try
        {
            var results = await syncService.SyncOrdersAsync(businessId, userId.Value, commands, cancellationToken);
            return Ok(results.Select(SyncOrderResultResponse.From).ToArray());
        }
        catch (SyncValidationException ex)
        {
            return BadRequest(new ProblemDetails { Title = ex.Message });
        }
        catch (BusinessAccessDeniedException)
        {
            return NotFound();
        }
    }

    private Guid? GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
