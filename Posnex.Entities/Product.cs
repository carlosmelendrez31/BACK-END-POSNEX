namespace Posnex.Entities;

public sealed class Product
{
    private Product() { }

    public Product(
        Guid id, Guid businessId, Guid categoryId, string name, string brand, string sku,
        string? barcode, decimal cost, decimal price, int stock, int minimumStock,
        string? imageUrl, DateTimeOffset now, Guid? clientRequestId = null)
    {
        Id = id;
        BusinessId = businessId;
        CategoryId = categoryId;
        Name = name;
        Brand = brand;
        Sku = sku;
        Barcode = barcode;
        Cost = cost;
        Price = price;
        Stock = stock;
        MinimumStock = minimumStock;
        ImageUrl = imageUrl;
        CreatedAt = now;
        UpdatedAt = now;
        ClientRequestId = clientRequestId;
    }

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public Guid CategoryId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Brand { get; private set; } = string.Empty;
    public string Sku { get; private set; } = string.Empty;
    public string? Barcode { get; private set; }
    public decimal Cost { get; private set; }
    public decimal Price { get; private set; }
    public int Stock { get; private set; }
    public int MinimumStock { get; private set; }
    public string? ImageUrl { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public bool IsDeleted { get; private set; }
    public Guid? ClientRequestId { get; private set; }
    public Category Category { get; private set; } = null!;

    public void UpdateDetails(
        Guid categoryId, string name, string brand, string sku, string? barcode,
        decimal cost, decimal price, int minimumStock, string? imageUrl, DateTimeOffset now)
    {
        CategoryId = categoryId;
        Name = name;
        Brand = brand;
        Sku = sku;
        Barcode = barcode;
        Cost = cost;
        Price = price;
        MinimumStock = minimumStock;
        ImageUrl = imageUrl;
        UpdatedAt = now;
    }

    public int ApplyStockDelta(int delta, DateTimeOffset now)
    {
        if (Stock + delta < 0)
            throw new InvalidOperationException("La salida supera las existencias disponibles.");
        var previous = Stock;
        Stock += delta;
        UpdatedAt = now;
        return previous;
    }

    public void SoftDelete(DateTimeOffset now)
    {
        IsDeleted = true;
        UpdatedAt = now;
    }
}
