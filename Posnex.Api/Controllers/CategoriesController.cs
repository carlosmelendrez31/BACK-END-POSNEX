using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Posnex.Api.Contracts.Catalog;
using Posnex.BLL.Catalog;

namespace Posnex.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/businesses/{businessId:guid}/categories")]
public sealed class CategoriesController(ICategoryService categoryService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<CategoryResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryResponse>>> List(Guid businessId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        var categories = await categoryService.ListAsync(businessId, userId.Value, cancellationToken);
        return Ok(categories.Select(CategoryResponse.From).ToArray());
    }

    [HttpGet("{categoryId:guid}")]
    public async Task<ActionResult<CategoryResponse>> Get(Guid businessId, Guid categoryId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        var category = await categoryService.GetAsync(businessId, categoryId, userId.Value, cancellationToken);
        return category is null ? NotFound() : Ok(CategoryResponse.From(category));
    }

    [HttpPost]
    [ProducesResponseType(typeof(CategoryResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<CategoryResponse>> Create(Guid businessId, CategoryRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        var category = await categoryService.CreateAsync(businessId, userId.Value,
            new CategoryCommand(request.Name, request.Description), cancellationToken);
        return CreatedAtAction(nameof(Get), new { businessId, categoryId = category.Id }, CategoryResponse.From(category));
    }

    [HttpPut("{categoryId:guid}")]
    public async Task<ActionResult<CategoryResponse>> Update(
        Guid businessId, Guid categoryId, CategoryRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        var category = await categoryService.UpdateAsync(businessId, categoryId, userId.Value,
            new CategoryCommand(request.Name, request.Description), cancellationToken);
        return category is null ? NotFound() : Ok(CategoryResponse.From(category));
    }

    [HttpDelete("{categoryId:guid}")]
    public async Task<IActionResult> Delete(Guid businessId, Guid categoryId, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        return await categoryService.DeleteAsync(businessId, categoryId, userId.Value, cancellationToken)
            ? NoContent() : NotFound();
    }

    private Guid? GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
