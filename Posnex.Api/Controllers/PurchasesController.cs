using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Posnex.Api.Contracts.Purchases;
using Posnex.BLL.Purchases;

namespace Posnex.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/businesses/{businessId:guid}/purchases")]
public sealed class PurchasesController(IPurchaseService purchaseService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PurchaseResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PurchaseResponse>>> List(Guid businessId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        var purchases = await purchaseService.ListAsync(businessId, userId.Value, cancellationToken);
        return Ok(purchases.Select(PurchaseResponse.From).ToArray());
    }

    [HttpGet("{purchaseId:guid}")]
    public async Task<ActionResult<PurchaseResponse>> Get(Guid businessId, Guid purchaseId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        var purchase = await purchaseService.GetAsync(businessId, purchaseId, userId.Value, cancellationToken);
        return purchase is null ? NotFound() : Ok(PurchaseResponse.From(purchase));
    }

    [HttpPost]
    [ProducesResponseType(typeof(PurchaseResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<PurchaseResponse>> Create(
        Guid businessId, CreatePurchaseRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        var purchase = await purchaseService.CreateAsync(businessId, userId.Value, request.ToCommand(), cancellationToken);
        return CreatedAtAction(nameof(Get), new { businessId, purchaseId = purchase.Id }, PurchaseResponse.From(purchase));
    }

    /// <summary>Corrige el proveedor o la nota. Para cambiar productos se cancela la compra y se registra otra.</summary>
    [HttpPut("{purchaseId:guid}")]
    public async Task<ActionResult<PurchaseResponse>> Update(
        Guid businessId, Guid purchaseId, UpdatePurchaseRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        var purchase = await purchaseService.UpdateAsync(businessId, purchaseId, userId.Value,
            new UpdatePurchaseCommand(request.SupplierName, request.Note), cancellationToken);
        return purchase is null ? NotFound() : Ok(PurchaseResponse.From(purchase));
    }

    /// <summary>Cancela la compra y resta las existencias que había sumado. Repetirla no tiene efecto.</summary>
    [HttpPost("{purchaseId:guid}/cancel")]
    public async Task<ActionResult<PurchaseResponse>> Cancel(Guid businessId, Guid purchaseId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        var purchase = await purchaseService.CancelAsync(businessId, purchaseId, userId.Value, cancellationToken);
        return purchase is null ? NotFound() : Ok(PurchaseResponse.From(purchase));
    }

    private Guid? GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
