using Posnex.BLL.Catalog;
using Posnex.Entities;

namespace Posnex.BLL.Notifications;

public sealed class PushSubscriptionService(IPushSubscriptionRepository repository) : IPushSubscriptionService
{
    private const int MaximumEndpointLength = 2048;

    /// <summary>
    /// Servicios de avisos de los navegadores. El servidor hace una petición a la dirección registrada,
    /// así que aceptar cualquier otra permitiría usarlo para llamar a direcciones ajenas o internas.
    /// </summary>
    private static readonly string[] AllowedWebHosts = ["fcm.googleapis.com", "updates.push.services.mozilla.com"];
    private static readonly string[] AllowedWebSuffixes = [".push.apple.com", ".notify.windows.com"];

    public Task RegisterUserAsync(Guid userId, RegisterPushCommand command, CancellationToken cancellationToken)
    {
        Validate(command);
        return repository.SaveForUserAsync(userId, command, cancellationToken);
    }

    public async Task RegisterGuestAsync(Guid guestToken, RegisterPushCommand command, CancellationToken cancellationToken)
    {
        Validate(command);
        if (!await repository.SaveForGuestAsync(guestToken, command, cancellationToken))
            throw new PosnexResourceNotFoundException("No se encontró el pedido.");
    }

    public Task UnregisterUserAsync(Guid userId, string? endpoint, CancellationToken cancellationToken) =>
        string.IsNullOrWhiteSpace(endpoint)
            ? Task.CompletedTask
            : repository.RemoveForUserAsync(userId, endpoint, cancellationToken);

    private static void Validate(RegisterPushCommand command)
    {
        if (string.IsNullOrWhiteSpace(command.Endpoint) || command.Endpoint.Length > MaximumEndpointLength)
            throw new CatalogValidationException("El dispositivo no es válido.");
        if (command.Channel == PushChannel.Firebase) return;

        if (!Uri.TryCreate(command.Endpoint, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length > 0
            || !(AllowedWebHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase)
                || AllowedWebSuffixes.Any(suffix => uri.Host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))))
            throw new CatalogValidationException("El servicio de avisos del navegador no es compatible.");
        if (command.PublicKey is not { Length: > 0 and <= 256 } || command.AuthSecret is not { Length: > 0 and <= 128 })
            throw new CatalogValidationException("Faltan las llaves de avisos del navegador.");
    }
}
