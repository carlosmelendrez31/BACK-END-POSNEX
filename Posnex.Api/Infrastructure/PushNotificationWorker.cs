using System.Threading.Channels;
using Posnex.BLL.Notifications;
using Posnex.Entities;

namespace Posnex.Api.Infrastructure;

/// <summary>Entrega los avisos fuera de la petición, para que un pedido no espere a Firebase ni al navegador.</summary>
public sealed class PushNotificationWorker(
    IServiceScopeFactory scopeFactory, PushSender sender, ILogger<PushNotificationWorker> logger)
    : BackgroundService, INotificationPublisher
{
    private const int QueueCapacity = 1_000;

    private readonly Channel<PushNotification> queue = Channel.CreateBounded<PushNotification>(
        new BoundedChannelOptions(QueueCapacity) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public void Publish(PushNotification notification) => queue.Writer.TryWrite(notification);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var notification in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await DeliverAsync(notification, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "No se pudo procesar un aviso push.");
            }
        }
    }

    private async Task DeliverAsync(PushNotification notification, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPushSubscriptionRepository>();
        IReadOnlyList<PushSubscription> subscriptions = notification switch
        {
            { OwnersOfBusinessId: { } businessId } => await repository.ListForBusinessOwnersAsync(businessId, cancellationToken),
            { GuestOrderId: { } orderId } => await repository.ListForGuestAsync(orderId, cancellationToken),
            _ => []
        };

        var expired = new List<Guid>();
        foreach (var subscription in subscriptions)
            if (await sender.SendAsync(subscription, notification, cancellationToken) == PushResult.Expired)
                expired.Add(subscription.Id);
        if (expired.Count > 0) await repository.RemoveAsync(expired, cancellationToken);
    }
}
