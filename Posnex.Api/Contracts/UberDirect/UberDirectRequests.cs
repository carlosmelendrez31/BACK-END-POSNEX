namespace Posnex.Api.Contracts.UberDirect;

/// <summary>Dirección que se envía al proveedor de entregas.</summary>
public sealed record UberAddressRequest(
    string? Street,
    string? Street2,
    string? City,
    string? State,
    string? ZipCode,
    string? Country,
    decimal? Latitude,
    decimal? Longitude,
    string? Notes);

/// <summary>Datos del punto de recogida necesarios para obtener una cotización.</summary>
public sealed record UberDeliveryQuoteRequest(UberAddressRequest? PickupAddress);

/// <summary>Dimensiones de un artículo del manifiesto, expresadas en las unidades configuradas para Uber Direct.</summary>
public sealed record UberManifestDimensionsRequest(decimal Length, decimal Height, decimal Depth);

/// <summary>Artículo que transportará el repartidor de Uber Direct.</summary>
public sealed record UberManifestItemRequest(
    string? Name,
    int Quantity,
    decimal? Weight,
    UberManifestDimensionsRequest? Dimensions);

/// <summary>Datos de recogida y manifiesto para crear una entrega a partir de una cotización.</summary>
public sealed record UberDeliveryCreateRequest(
    Guid QuoteId,
    string? PickupName,
    string? PickupPhoneNumber,
    UberAddressRequest? PickupAddress,
    IReadOnlyList<UberManifestItemRequest>? ManifestItems);
