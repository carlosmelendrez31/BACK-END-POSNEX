namespace Posnex.Entities;

public enum StockMovementType
{
    Initial = 1,
    Entry = 2,
    Exit = 3
}

public sealed class StockMovement
{
    private StockMovement() { }

    public StockMovement(
        Guid id, Guid businessId, Guid productId, Guid userId, StockMovementType type,
        int quantityDelta, int stockBefore, int stockAfter, string? note, DateTimeOffset createdAt,
        Guid? clientRequestId = null)
    {
        Id = id;
        BusinessId = businessId;
        ProductId = productId;
        UserId = userId;
        Type = type;
        QuantityDelta = quantityDelta;
        StockBefore = stockBefore;
        StockAfter = stockAfter;
        Note = note;
        CreatedAt = createdAt;
        ClientRequestId = clientRequestId;
    }

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid UserId { get; private set; }
    public StockMovementType Type { get; private set; }
    public int QuantityDelta { get; private set; }
    public int StockBefore { get; private set; }
    public int StockAfter { get; private set; }
    public string? Note { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Guid? ClientRequestId { get; private set; }
}
