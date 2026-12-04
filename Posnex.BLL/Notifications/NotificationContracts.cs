using Posnex.Entities;

namespace Posnex.BLL.Notifications;

/// <summary>Aviso para los dueños de un negocio o para el invitado que hizo un pedido.</summary>
/// <param name="Path">Pantalla web que se abre al tocarlo.</param>
/// <param name="Data">Identificadores para abrir el pedido en la app. Nunca lleva datos personales del cliente.</param>
public sealed record PushNotification(
    Guid? OwnersOfBusinessId, Guid? GuestOrderId, string Title, string Body, string Path,
    IReadOnlyDictionary<string, string> Data);

public interface INotificationPublisher
{
    /// <summary>Encola el aviso sin esperar a que se entregue. Un aviso fallido no afecta al pedido.</summary>
    void Publish(PushNotification notification);
}

public sealed record RegisterPushCommand(PushChannel Channel, string Endpoint, string? PublicKey, string? AuthSecret);

public interface IPushSubscriptionRepository
{
    Task SaveForUserAsync(Guid userId, RegisterPushCommand command, CancellationToken cancellationToken);
    Task<bool> SaveForGuestAsync(Guid guestToken, RegisterPushCommand command, CancellationToken cancellationToken);
    Task RemoveForUserAsync(Guid userId, string endpoint, CancellationToken cancellationToken);
    Task<IReadOnlyList<PushSubscription>> ListForBusinessOwnersAsync(Guid businessId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PushSubscription>> ListForGuestAsync(Guid orderId, CancellationToken cancellationToken);
    Task RemoveAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}

public interface IPushSubscriptionService
{
    Task RegisterUserAsync(Guid userId, RegisterPushCommand command, CancellationToken cancellationToken);
    Task RegisterGuestAsync(Guid guestToken, RegisterPushCommand command, CancellationToken cancellationToken);
    Task UnregisterUserAsync(Guid userId, string? endpoint, CancellationToken cancellationToken);
}
