using System.Text.Json.Serialization;

namespace Posnex.Entities;

/// <summary>Dirección guardada en <c>orders.dropoff_address</c>, con los mismos nombres que usan la sincronización y Uber Direct.</summary>
public sealed record DeliveryAddress(
    [property: JsonPropertyName("street")] string Street,
    [property: JsonPropertyName("street2")] string? Neighborhood,
    [property: JsonPropertyName("city")] string City,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("zip")] string ZipCode,
    [property: JsonPropertyName("country")] string Country,
    [property: JsonPropertyName("lat")] double? Latitude,
    [property: JsonPropertyName("lng")] double? Longitude,
    [property: JsonPropertyName("notes")] string? Notes);
