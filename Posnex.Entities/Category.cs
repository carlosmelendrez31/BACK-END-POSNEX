
namespace Posnex.Entities;

public sealed class Category
{
    private Category() { }

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public bool IsDeleted { get; private set; }

    public Category(
        Guid businessId,
        string name,
        string? description,
        DateTimeOffset now)
    {
        if (businessId == Guid.Empty)
            throw new ArgumentException("El negocio es obligatorio.");

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException(
                "El nombre de la categoría es obligatorio.");

        Id = Guid.NewGuid();
        BusinessId = businessId;
        Name = name.Trim();
        Description = NormalizeOptionalText(description);
        CreatedAt = now;
        UpdatedAt = now;
        IsDeleted = false;
    }

    public void Update(
        string name,
        string? description,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException(
                "El nombre de la categoría es obligatorio.");

        Name = name.Trim();
        Description = NormalizeOptionalText(description);
        UpdatedAt = now;
    }

    public void SoftDelete(DateTimeOffset now)
    {
        IsDeleted = true;
        UpdatedAt = now;
    }

    private static string? NormalizeOptionalText(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }
}
