using System.ComponentModel.DataAnnotations;
using Posnex.Entities;

namespace Posnex.Api.Contracts.Catalog;

public sealed class CategoryRequest
{
    [Required, StringLength(80, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; init; }
}

public sealed record CategoryResponse(Guid Id, Guid BusinessId, string Name, string? Description,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)
{
    public static CategoryResponse From(Category category) => new(category.Id, category.BusinessId,
        category.Name, category.Description, category.CreatedAt, category.UpdatedAt);
}
