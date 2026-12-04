namespace Posnex.Api.Infrastructure;

/// <summary>Avisos push. Los secretos se configuran en el servidor, nunca en la app ni en la web.</summary>
public sealed class PushOptions
{
    /// <summary>Dirección de la web donde se abre el link para pedir, por ejemplo https://posnex.example.</summary>
    public string? PublicWebUrl { get; set; }

    /// <summary>Contenido del JSON de la cuenta de servicio de Firebase (secreto).</summary>
    public string? FirebaseServiceAccountJson { get; set; }

    public string? WebPushPublicKey { get; set; }

    /// <summary>Llave VAPID privada (secreto).</summary>
    public string? WebPushPrivateKey { get; set; }

    public bool FirebaseEnabled => !string.IsNullOrWhiteSpace(FirebaseServiceAccountJson);

    public bool WebPushEnabled => !string.IsNullOrWhiteSpace(WebPushPublicKey)
        && !string.IsNullOrWhiteSpace(WebPushPrivateKey) && !string.IsNullOrWhiteSpace(PublicWebUrl);
}
