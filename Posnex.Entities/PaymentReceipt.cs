namespace Posnex.Entities;

/// <summary>Comprobante de transferencia que sube el cliente. Cada pedido conserva solo el último.</summary>
public sealed class PaymentReceipt
{
    public const int MaximumBytes = 5 * 1024 * 1024;

    private PaymentReceipt() { }

    public PaymentReceipt(Guid orderId, string contentType, byte[] content, DateTimeOffset now)
    {
        if (content.Length is 0 or > MaximumBytes) throw new ArgumentOutOfRangeException(nameof(content));
        OrderId = orderId;
        Replace(contentType, content, now);
    }

    public Guid OrderId { get; private set; }
    public string ContentType { get; private set; } = string.Empty;
    public byte[] Content { get; private set; } = [];
    public int Size { get; private set; }
    public DateTimeOffset UploadedAt { get; private set; }

    public void Replace(string contentType, byte[] content, DateTimeOffset now)
    {
        if (content.Length is 0 or > MaximumBytes) throw new ArgumentOutOfRangeException(nameof(content));
        ContentType = contentType;
        Content = content;
        Size = content.Length;
        UploadedAt = now;
    }
}
