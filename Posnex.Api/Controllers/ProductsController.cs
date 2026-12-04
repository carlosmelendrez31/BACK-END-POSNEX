using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Posnex.Api.Contracts.Catalog;
using Posnex.BLL.Catalog;
using Posnex.Entities;

namespace Posnex.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/businesses/{businessId:guid}/products")]
public sealed class ProductsController(IProductService productService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ProductResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProductResponse>>> List(
        Guid businessId, [FromQuery] string? search, [FromQuery] Guid? categoryId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        var products = await productService.ListAsync(businessId, userId.Value, search, categoryId, cancellationToken);
        return Ok(products.Select(ProductResponse.From).ToArray());
    }

    [HttpGet("{productId:guid}")]
    public async Task<ActionResult<ProductResponse>> Get(Guid businessId, Guid productId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        var product = await productService.GetAsync(businessId, productId, userId.Value, cancellationToken);
        return product is null ? NotFound() : Ok(ProductResponse.From(product));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ProductResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<ProductResponse>> Create(Guid businessId, ProductRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        var command = ToCommand(request);
        var product = await productService.CreateAsync(businessId, userId.Value,
            new CreateProductCommand(command, request.Stock ?? request.InitialStock, request.ClientRequestId), cancellationToken);
        return CreatedAtAction(nameof(Get), new { businessId, productId = product.Id }, ProductResponse.From(product));
    }

    [HttpPut("{productId:guid}")]
    public async Task<ActionResult<ProductResponse>> Update(
        Guid businessId, Guid productId, ProductRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        var product = await productService.UpdateAsync(businessId, productId, userId.Value,
            ToCommand(request), cancellationToken);
        return product is null ? NotFound() : Ok(ProductResponse.From(product));
    }

    [HttpDelete("{productId:guid}")]
    public async Task<IActionResult> Delete(Guid businessId, Guid productId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        return await productService.DeleteAsync(businessId, productId, userId.Value, cancellationToken)
            ? NoContent() : NotFound();
    }

    private static ProductCommand ToCommand(ProductRequest request) => new(request.CategoryId, request.Name,
        request.Brand, request.Sku, request.Barcode, request.Cost, request.Price, request.MinimumStock ?? request.MinStock,
        request.ImageUrl, request.TrackStock, request.IsActive, request.Stock);

    private Guid? GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(value, out var id) ? id : null;
    }
}

[ApiController]
[Authorize]
[Route("api/v1/businesses/{businessId:guid}/products/{productId:guid}/stock-movements")]
public sealed class StockMovementsController(IStockMovementService movementService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<StockMovementResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StockMovementResponse>>> List(
        Guid businessId, Guid productId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        var movements = await movementService.ListAsync(businessId, productId, userId.Value, cancellationToken);
        return Ok(movements.Select(StockMovementResponse.From).ToArray());
    }

    [HttpPost]
    [ProducesResponseType(typeof(StockMovementResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<StockMovementResponse>> Create(
        Guid businessId, Guid productId, StockMovementRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        if (!Enum.TryParse<StockMovementType>(request.Type, true, out var type)
            || type is not (StockMovementType.Entry or StockMovementType.Exit))
            return BadRequest(new ProblemDetails { Title = "El tipo debe ser Entry o Exit." });
        var movement = await movementService.CreateAsync(businessId, productId, userId.Value,
            new StockMovementCommand(type, request.Quantity, request.Note, request.ClientRequestId), cancellationToken);
        return CreatedAtAction(nameof(List), new { businessId, productId }, StockMovementResponse.From(movement));
    }

    private Guid? GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
