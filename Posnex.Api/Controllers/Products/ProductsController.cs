
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Posnex.Api.Contracts.Products;
using Posnex.BLL.Products;

namespace Posnex.Api.Controllers.Products;

[ApiController]
[Authorize]
[Route("api/v1/businesses/{businessId:guid}")]
public sealed class ProductsController(IProductService productService)
    : ControllerBase
{
    [HttpGet("products")]
    [ProducesResponseType(typeof(IReadOnlyList<ProductResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ProductResponse>>> List(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
            return Unauthorized();

        var products = await productService.ListAsync(
            businessId,
            userId.Value,
            cancellationToken);

        return Ok(products);
    }

    [HttpGet("categories")]
    [ProducesResponseType(typeof(IReadOnlyList<CategoryResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryResponse>>> ListCategories(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
            return Unauthorized();

        var categories = await productService.ListCategoriesAsync(
            businessId,
            userId.Value,
            cancellationToken);

        return Ok(categories);
    }

    [HttpPost("products")]
    [ProducesResponseType(typeof(ProductResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProductResponse>> Create(
        Guid businessId,
        CreateProductRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
            return Unauthorized();

        var created = await productService.CreateAsync(
            businessId,
            userId.Value,
            request.ToCommand(),
            cancellationToken);

        return StatusCode(
            StatusCodes.Status201Created,
            created);
    }

    [HttpPut("products/{id:guid}")]
    [ProducesResponseType(typeof(ProductResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductResponse>> Update(
        Guid businessId,
        Guid id,
        UpdateProductRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
            return Unauthorized();

        var updated = await productService.UpdateAsync(
            businessId,
            userId.Value,
            id,
            request.ToCommand(),
            cancellationToken);

        return updated is null
            ? NotFound()
            : Ok(updated);
    }

    [HttpDelete("products/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        Guid businessId,
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null)
            return Unauthorized();

        var deleted = await productService.DeleteAsync(
            businessId,
            userId.Value,
            id,
            cancellationToken);

        return deleted
            ? NoContent()
            : NotFound();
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
