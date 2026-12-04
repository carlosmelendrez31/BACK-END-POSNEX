namespace Posnex.Entities;

public enum PushChannel
{
    /// <summary>App Android, por Firebase Cloud Messaging.</summary>
    Firebase = 1,
    /// <summary>Navegador, por Web Push.</summary>
    Web = 2
}

/// <summary>Dispositivo que recibe avisos: de un usuario del negocio o de un pedido de invitado.</summary>
public sealed class PushSubscription
{
    private PushSubscription() { }

    public PushSubscription(PushChannel channel, string endpoint, DateTimeOffset now)
    {
        Id = Guid.NewGuid();
        Channel = channel;
        Endpoint = endpoint;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }
    public Guid? UserId { get; private set; }
    public Guid? OrderId { get; private set; }
    public PushChannel Channel { get; private set; }

    /// <summary>Token de Firebase o dirección del servicio de avisos del navegador.</summary>
    public string Endpoint { get; private set; } = string.Empty;
    public string? PublicKey { get; private set; }
    public string? AuthSecret { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>El dispositivo pasa al último usuario que inició sesión en él.</summary>
    public void AssignToUser(Guid userId, string? publicKey, string? authSecret, DateTimeOffset now)
    {
        UserId = userId;
        Refresh(publicKey, authSecret, now);
    }

    public void AssignToOrder(Guid orderId, string? publicKey, string? authSecret, DateTimeOffset now)
    {
        OrderId = orderId;
        Refresh(publicKey, authSecret, now);
    }

    private void Refresh(string? publicKey, string? authSecret, DateTimeOffset now)
    {
        PublicKey = publicKey;
        AuthSecret = authSecret;
        UpdatedAt = now;
    }
}
