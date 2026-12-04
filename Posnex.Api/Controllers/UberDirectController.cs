using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Posnex.Api.Contracts.UberDirect;
using Posnex.BLL.Common;
using Posnex.BLL.UberDirect;

namespace Posnex.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/businesses/{businessId:guid}/orders/{orderId:guid}/deliveries")]
public sealed class UberDirectController(IUberDirectService uberDirectService) : ControllerBase
{
    /// <summary>Obtiene y guarda una cotización de Uber Direct para un pedido a domicilio.</summary>
    [HttpPost("~/api/v1/businesses/{businessId:guid}/orders/{orderId:guid}/delivery-quotes")]
    [ProducesResponseType(typeof(UberDeliveryQuoteResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UberDeliveryQuoteResponse>> CreateQuote(
        Guid businessId,
        Guid orderId,
        UberDeliveryQuoteRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        if (request.PickupAddress is null) return BadRequest(new ProblemDetails { Title = "pickupAddress es obligatorio." });

        try
        {
            var quote = await uberDirectService.CreateQuoteAsync(
                businessId, userId.Value, orderId, ToAddress(request.PickupAddress), cancellationToken);
            return quote is null ? NotFound() : Ok(UberDeliveryQuoteResponse.From(quote));
        }
        catch (BusinessAccessDeniedException)
        {
            return NotFound();
        }
        catch (UberDirectValidationException exception)
        {
            return BadRequest(new ProblemDetails { Title = exception.Message });
        }
        catch (UberDirectNotConfiguredException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ProblemDetails { Title = "Uber Direct no está configurado." });
        }
        catch (UberDirectProviderException)
        {
            return StatusCode(StatusCodes.Status502BadGateway,
                new ProblemDetails { Title = "No se pudo obtener la cotización de Uber Direct." });
        }
    }

    /// <summary>Crea una entrega de Uber Direct usando una cotización vigente del mismo pedido.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(UberDeliveryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(UberDeliveryResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UberDeliveryResponse>> CreateDelivery(
        Guid businessId,
        Guid orderId,
        UberDeliveryCreateRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();
        if (request.PickupAddress is null)
            return BadRequest(new ProblemDetails { Title = "pickupAddress es obligatorio." });

        try
        {
            var result = await uberDirectService.CreateDeliveryAsync(
                businessId,
                userId.Value,
                orderId,
                request.QuoteId,
                request.PickupName ?? string.Empty,
                request.PickupPhoneNumber ?? string.Empty,
                ToAddress(request.PickupAddress),
                request.ManifestItems?.Select(ToManifestItem).ToArray() ?? [],
                cancellationToken);

            if (result is null) return NotFound();
            var response = UberDeliveryResponse.From(result.Delivery);
            if (result.AlreadyExisted) return Ok(response);

            return CreatedAtAction(
                nameof(GetDelivery),
                new { businessId, orderId },
                response);
        }
        catch (BusinessAccessDeniedException)
        {
            return NotFound();
        }
        catch (UberDirectValidationException exception)
        {
            return BadRequest(new ProblemDetails { Title = exception.Message });
        }
        catch (UberDirectNotConfiguredException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new ProblemDetails { Title = "Uber Direct no está configurado." });
        }
        catch (UberDirectProviderException)
        {
            return StatusCode(StatusCodes.Status502BadGateway,
                new ProblemDetails { Title = "No se pudo solicitar la entrega a Uber Direct." });
        }
    }

    /// <summary>Consulta el estado interno, enlace de rastreo y datos del repartidor.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(UberDeliveryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UberDeliveryResponse>> GetDelivery(
        Guid businessId,
        Guid orderId,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();

        try
        {
            var delivery = await uberDirectService.GetDeliveryAsync(
                businessId, userId.Value, orderId, cancellationToken);
            return delivery is null ? NotFound() : Ok(UberDeliveryResponse.From(delivery));
        }
        catch (BusinessAccessDeniedException)
        {
            return NotFound();
        }
    }

    private static UberAddress ToAddress(UberAddressRequest address) => new(
        address.Street ?? string.Empty,
        address.Street2,
        address.City ?? string.Empty,
        address.State ?? string.Empty,
        address.ZipCode ?? string.Empty,
        address.Country ?? string.Empty,
        address.Latitude,
        address.Longitude,
        address.Notes);

    private static UberManifestItem ToManifestItem(UberManifestItemRequest item) => new(
        item.Name ?? string.Empty,
        item.Quantity,
        item.Weight,
        item.Dimensions is null
            ? null
            : new UberManifestDimensions(
                item.Dimensions.Length, item.Dimensions.Height, item.Dimensions.Depth));

    private Guid? GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
