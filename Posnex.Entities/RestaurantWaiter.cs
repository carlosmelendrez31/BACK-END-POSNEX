
namespace Posnex.Entities;

public sealed class RestaurantWaiter
{
    private RestaurantWaiter() { }

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }

    public string Name { get; private set; } = string.Empty;
    public string? Phone { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>Cuenta con la que el mesero entra a tomar comandas; nula si el dueño no le dio acceso.</summary>
    public Guid? UserId { get; private set; }
    public string? Username { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public RestaurantWaiter(
        Guid businessId,
        string name,
        string? phone,
        DateTimeOffset now)
    {
        if (businessId == Guid.Empty)
            throw new ArgumentException("El negocio es obligatorio.");

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("El nombre del mesero es obligatorio.");

        Id = Guid.NewGuid();
        BusinessId = businessId;
        Name = name.Trim();
        Phone = Normalize(phone);
        IsActive = true;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public void Update(
        string name,
        string? phone,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("El nombre del mesero es obligatorio.");

        Name = name.Trim();
        Phone = Normalize(phone);
        UpdatedAt = now;
    }

    public void LinkAccount(Guid userId, string username, DateTimeOffset now)
    {
        if (userId == Guid.Empty || string.IsNullOrWhiteSpace(username))
            throw new ArgumentException("La cuenta del mesero no es válida.");
        UserId = userId;
        Username = username;
        UpdatedAt = now;
    }

    public void Rename(string username, DateTimeOffset now)
    {
        if (UserId is null) throw new InvalidOperationException("El mesero no tiene cuenta.");
        Username = username;
        UpdatedAt = now;
    }

    public void SetActive(bool active, DateTimeOffset now)
    {
        IsActive = active;
        UpdatedAt = now;
    }

    private static string? Normalize(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }
}
