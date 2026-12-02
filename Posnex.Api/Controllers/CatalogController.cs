using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Posnex.Api.Contracts.Catalog;
using Posnex.BLL.Catalog;
using Posnex.BLL.Common;

namespace Posnex.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/businesses/{businessId:guid}/catalog")]
public sealed class CatalogController(ICatalogService catalogService) : ControllerBase
{
    /// <summary>Catálogo para el caché offline. Sin "since" regresa todo; con "since" solo lo cambiado.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(CatalogResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CatalogResponse>> Get(
        Guid businessId,
        [FromQuery] DateTimeOffset? since,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();

        try
        {
            var delta = await catalogService.GetChangesAsync(businessId, userId.Value, since, cancellationToken);
            return Ok(CatalogResponse.From(delta));
        }
        catch (BusinessAccessDeniedException)
        {
            return NotFound();   // igual que Businesses: no revelar si el negocio existe
        }
    }

    private Guid? GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
