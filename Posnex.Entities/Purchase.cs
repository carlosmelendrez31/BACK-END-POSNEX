namespace Posnex.Entities;

public enum PurchaseStatus
{
    Received = 1,
    Cancelled = 2
}

/// <summary>Mercancía recibida de un proveedor. No se borra: se cancela y sus existencias se revierten.</summary>
public sealed class Purchase
{
    private Purchase() { }

    public Purchase(Guid businessId, Guid clientRequestId, Guid createdBy, string folio,
        string supplierName, string? note, DateTimeOffset now)
    {
        Id = Guid.NewGuid();
        BusinessId = businessId;
        ClientRequestId = clientRequestId;
        CreatedBy = createdBy;
        Folio = folio;
        SupplierName = supplierName;
        Note = note;
        Status = PurchaseStatus.Received;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public Guid ClientRequestId { get; private set; }
    public Guid CreatedBy { get; private set; }
    public string Folio { get; private set; } = string.Empty;
    public string SupplierName { get; private set; } = string.Empty;
    public string? Note { get; private set; }
    public PurchaseStatus Status { get; private set; }
    public decimal Total { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public List<PurchaseItem> Items { get; private set; } = [];

    public void AddItem(Product product, int quantity, decimal unitCost)
    {
        var item = new PurchaseItem(Id, product.Id, product.Name, quantity, unitCost, product.TrackStock);
        Items.Add(item);
        Total += item.LineTotal;
    }

    public void UpdateDetails(string supplierName, string? note, DateTimeOffset now)
    {
        SupplierName = supplierName;
        Note = note;
        UpdatedAt = now;
    }

    public void Cancel(DateTimeOffset now)
    {
        Status = PurchaseStatus.Cancelled;
        UpdatedAt = now;
    }
}

public sealed class PurchaseItem
{
    private PurchaseItem() { }

    public PurchaseItem(Guid purchaseId, Guid productId, string productName, int quantity, decimal unitCost, bool stockApplied)
    {
        Id = Guid.NewGuid();
        PurchaseId = purchaseId;
        ProductId = productId;
        ProductName = productName;
        Quantity = quantity;
        UnitCost = unitCost;
        LineTotal = quantity * unitCost;
        StockApplied = stockApplied;
    }

    public Guid Id { get; private set; }
    public Guid PurchaseId { get; private set; }
    public Guid ProductId { get; private set; }
    public string ProductName { get; private set; } = string.Empty;
    public int Quantity { get; private set; }
    public decimal UnitCost { get; private set; }
    public decimal LineTotal { get; private set; }

    /// <summary>Indica si la compra sumó existencias, para revertir solo lo que de verdad se sumó.</summary>
    public bool StockApplied { get; private set; }
}
