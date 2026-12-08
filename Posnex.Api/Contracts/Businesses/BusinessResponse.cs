using Posnex.Entities;

namespace Posnex.Api.Contracts.Businesses;

public sealed record BusinessResponse(
    Guid Id,
    string Name,
    string Type,
    string PrimaryColor,
    string SecondaryColor,
    string? LogoUrl,
    string AccentColor,
    string Theme,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static BusinessResponse From(Business business) => new(
        business.Id,
        business.Name,
        business.Type.ToString(),
        business.PrimaryColor,
        business.SecondaryColor,
        business.LogoUrl,
        business.AccentColor,
        business.Theme,
        business.CreatedAt,
        business.UpdatedAt);
}
