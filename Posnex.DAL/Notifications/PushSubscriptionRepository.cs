using Microsoft.EntityFrameworkCore;
using Npgsql;
using Posnex.BLL.Notifications;
using Posnex.DAL.Persistence;
using Posnex.Entities;

namespace Posnex.DAL.Notifications;

public sealed class PushSubscriptionRepository(PosnexDbContext dbContext) : IPushSubscriptionRepository
{
    public Task SaveForUserAsync(Guid userId, RegisterPushCommand command, CancellationToken cancellationToken) =>
        SaveAsync(command, (subscription, now) =>
            subscription.AssignToUser(userId, command.PublicKey, command.AuthSecret, now), cancellationToken);

    public async Task<bool> SaveForGuestAsync(
        Guid guestToken, RegisterPushCommand command, CancellationToken cancellationToken)
    {
        var orderId = await dbContext.Orders.Where(order => order.GuestToken == guestToken)
            .Select(order => (Guid?)order.Id).SingleOrDefaultAsync(cancellationToken);
        if (orderId is null) return false;
        await SaveAsync(command, (subscription, now) =>
            subscription.AssignToOrder(orderId.Value, command.PublicKey, command.AuthSecret, now), cancellationToken);
        return true;
    }

    public Task RemoveForUserAsync(Guid userId, string endpoint, CancellationToken cancellationToken) =>
        dbContext.PushSubscriptions
            .Where(subscription => subscription.Endpoint == endpoint && subscription.UserId == userId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(subscription => subscription.UserId, (Guid?)null)
                .SetProperty(subscription => subscription.UpdatedAt, DateTimeOffset.UtcNow), cancellationToken);

    public async Task<IReadOnlyList<PushSubscription>> ListForBusinessOwnersAsync(
        Guid businessId, CancellationToken cancellationToken) =>
        await dbContext.PushSubscriptions.AsNoTracking()
            .Where(subscription => dbContext.BusinessMemberships.Any(membership => membership.BusinessId == businessId
                && membership.UserId == subscription.UserId && membership.IsActive && membership.Role == BusinessRole.Owner))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PushSubscription>> ListForGuestAsync(Guid orderId, CancellationToken cancellationToken) =>
        await dbContext.PushSubscriptions.AsNoTracking()
            .Where(subscription => subscription.OrderId == orderId).ToListAsync(cancellationToken);

    public Task RemoveAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        dbContext.PushSubscriptions.Where(subscription => ids.Contains(subscription.Id)).ExecuteDeleteAsync(cancellationToken);

    private async Task SaveAsync(
        RegisterPushCommand command, Action<PushSubscription, DateTimeOffset> assign, CancellationToken cancellationToken)
    {
        try
        {
            await FindOrAddAsync();
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        })
        {
            // El mismo dispositivo se registró en otra petición simultánea: ahora ya existe y solo se asigna.
            dbContext.ChangeTracker.Clear();
            await FindOrAddAsync();
        }

        async Task FindOrAddAsync()
        {
            var now = DateTimeOffset.UtcNow;
            var subscription = await dbContext.PushSubscriptions
                .SingleOrDefaultAsync(value => value.Endpoint == command.Endpoint, cancellationToken);
            if (subscription is null)
            {
                subscription = new PushSubscription(command.Channel, command.Endpoint, now);
                dbContext.PushSubscriptions.Add(subscription);
            }
            assign(subscription, now);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
