
namespace Posnex.Entities;

public sealed class StockMovement
{
    private StockMovement() { }

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid UserId { get; private set; }

    public string Type { get; private set; } = string.Empty;
    public int QuantityDelta { get; private set; }
    public int StockBefore { get; private set; }
    public int StockAfter { get; private set; }

    public string? Note { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public StockMovement(
        Guid businessId,
        Guid productId,
        Guid userId,
        string type,
        int quantityDelta,
        int stockBefore,
        int stockAfter,
        string? note,
        DateTimeOffset now)
    {
        if (businessId == Guid.Empty)
            throw new ArgumentException("El negocio es obligatorio.");

        if (productId == Guid.Empty)
            throw new ArgumentException("El producto es obligatorio.");

        if (userId == Guid.Empty)
            throw new ArgumentException("El usuario es obligatorio.");

        if (string.IsNullOrWhiteSpace(type))
            throw new ArgumentException("El tipo de movimiento es obligatorio.");

        if (stockBefore < 0 || stockAfter < 0)
            throw new ArgumentOutOfRangeException(nameof(stockBefore));

        if (stockAfter - stockBefore != quantityDelta)
            throw new ArgumentException("El movimiento no coincide con las existencias.");

        Id = Guid.NewGuid();
        BusinessId = businessId;
        ProductId = productId;
        UserId = userId;
        Type = type;
        QuantityDelta = quantityDelta;
        StockBefore = stockBefore;
        StockAfter = stockAfter;
        Note = note;
        CreatedAt = now;
    }
}
