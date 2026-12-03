
namespace Posnex.Entities;

public sealed class Product
{
    private Product() { }

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Sku { get; private set; } = string.Empty;
    public decimal Price { get; private set; }
    public bool TrackStock { get; private set; }
    public int Stock { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public Guid CategoryId { get; private set; }
    public string Brand { get; private set; } = string.Empty;
    public string? Barcode { get; private set; }
    public decimal Cost { get; private set; }
    public int MinimumStock { get; private set; }
    public string? ImageUrl { get; private set; }
    public bool IsDeleted { get; private set; }

    public Product(
        Guid businessId,
        Guid categoryId,
        string name,
        string sku,
        string brand,
        string? barcode,
        decimal cost,
        decimal price,
        int stock,
        int minimumStock,
        bool trackStock,
        bool isActive,
        string? imageUrl,
        DateTimeOffset now)
    {
        if (businessId == Guid.Empty)
            throw new ArgumentException("El negocio es obligatorio.");

        if (categoryId == Guid.Empty)
            throw new ArgumentException("La categoría es obligatoria.");

        Id = Guid.NewGuid();
        BusinessId = businessId;
        CategoryId = categoryId;
        Name = name.Trim();
        Sku = sku.Trim();
        Brand = brand.Trim();
        Barcode = NormalizeOptionalText(barcode);
        Cost = cost;
        Price = price;
        Stock = stock;
        MinimumStock = minimumStock;
        TrackStock = trackStock;
        IsActive = isActive;
        ImageUrl = NormalizeOptionalText(imageUrl);
        CreatedAt = now;
        UpdatedAt = now;
        IsDeleted = false;
    }

    public void Update(
        Guid categoryId,
        string name,
        string sku,
        string brand,
        string? barcode,
        decimal cost,
        decimal price,
        int stock,
        int minimumStock,
        bool trackStock,
        bool isActive,
        string? imageUrl,
        DateTimeOffset now)
    {
        if (categoryId == Guid.Empty)
            throw new ArgumentException("La categoría es obligatoria.");

        CategoryId = categoryId;
        Name = name.Trim();
        Sku = sku.Trim();
        Brand = brand.Trim();
        Barcode = NormalizeOptionalText(barcode);
        Cost = cost;
        Price = price;
        MinimumStock = minimumStock;
        TrackStock = trackStock;
        IsActive = isActive;
        ImageUrl = NormalizeOptionalText(imageUrl);

        // Si se desactiva el control de existencias, se conserva el stock.
        Stock = stock;

        UpdatedAt = now;
    }

    public void DecreaseStock(int quantity, DateTimeOffset now)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity));

        if (TrackStock && Stock < quantity)
            throw new InvalidOperationException(
                $"Existencias insuficientes para el producto {Name}.");

        if (TrackStock)
            Stock -= quantity;

        UpdatedAt = now;
    }

    
public void RestoreStock(int quantity, DateTimeOffset now)
{
    if (quantity <= 0)
        throw new ArgumentOutOfRangeException(nameof(quantity));

    if (TrackStock)
    {
        Stock = checked(Stock + quantity);
    }

    UpdatedAt = now;
}

    public void SoftDelete(DateTimeOffset now)
    {
        IsDeleted = true;
        IsActive = false;
        UpdatedAt = now;
    }

    private static string? NormalizeOptionalText(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }
}
