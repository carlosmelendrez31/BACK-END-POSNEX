
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Posnex.Api.Contracts.Sales;
using Posnex.BLL.Businesses;
using Posnex.BLL.Sales;

namespace Posnex.Api.Controllers.Sales;

[ApiController]
[Authorize]
[Route("api/v1/businesses/{businessId:guid}/sales")]
public sealed class SalesController(ISaleService saleService, ILogger<SalesController> logger) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(SaleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SaleResponse>> Create(
        Guid businessId,
        [FromBody] CreateSaleRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();

        if (userId is null)
            return Unauthorized();

        if (request.Items is null || request.Items.Count == 0)
            throw new BusinessValidationException(
                "La venta debe contener al menos un producto.");

        if (request.Payments is null || request.Payments.Count == 0)
            throw new BusinessValidationException(
                "Debes registrar al menos un método de pago.");

        var command = request.ToCommand();

        var order = await saleService.CreateAsync(
            businessId,
            userId.Value,
            command,
            cancellationToken);

        logger.LogInformation("Venta {SaleId} registrada en el negocio {BusinessId}: {Items} productos por {Total} MXN",
            order.Id, businessId, order.Items.Sum(item => item.Quantity), order.Total);
        return Ok(SaleResponse.FromEntity(order));
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(IReadOnlyList<SaleResponse>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<SaleResponse>>> List(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();

        if (userId is null)
            return Unauthorized();

        var orders = await saleService.ListAsync(
            businessId,
            userId.Value,
            cancellationToken);

        var response = orders
            .Select(SaleResponse.FromEntity)
            .ToList();

        return Ok(response);
    }

    private Guid? GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue("sub");

        return Guid.TryParse(value, out var id)
            ? id
            : null;
    }
}
