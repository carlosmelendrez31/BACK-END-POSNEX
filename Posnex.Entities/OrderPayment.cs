
namespace Posnex.Entities;

public sealed class OrderPayment
{
    private OrderPayment() { }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public string Method { get; private set; } = string.Empty;
    public decimal Amount { get; private set; }
    public string? Reference { get; private set; }
    /// <summary>Mesero que cobró en la mesa; nulo si se cobró en caja.</summary>
    public Guid? CollectedByWaiterId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public OrderPayment(
        Guid orderId,
        string method,
        decimal amount,
        string? reference,
        DateTimeOffset now,
        Guid? collectedByWaiterId = null)
    {
        if (orderId == Guid.Empty)
            throw new ArgumentException("La venta es obligatoria.");

        if (method is not ("cash" or "card" or "transfer"))
            throw new ArgumentException("Método de pago no válido.");

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount));

        Id = Guid.NewGuid();
        OrderId = orderId;
        Method = method;
        Amount = amount;
        Reference = reference;
        CollectedByWaiterId = collectedByWaiterId;
        CreatedAt = now;
    }
}
