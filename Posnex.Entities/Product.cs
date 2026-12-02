namespace Posnex.Entities;

public sealed class Product
{
    private Product() { }

    public Product(
        Guid id,
        Guid businessId,
        string name,
        string? sku,
        decimal price,
        bool trackStock,
        int stock,
        DateTimeOffset now)
    {
        Id = id;
        BusinessId = businessId;
        Name = name;
        Sku = sku;
        Price = price;
        TrackStock = trackStock;
        Stock = stock;
        IsActive = true;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Sku { get; private set; }
    public decimal Price { get; private set; }
    public bool TrackStock { get; private set; }
    public int Stock { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
}
