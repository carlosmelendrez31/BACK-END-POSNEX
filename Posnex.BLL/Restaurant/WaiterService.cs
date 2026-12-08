using Posnex.BLL.Common;

namespace Posnex.BLL.Restaurant;

public sealed class WaiterService(IRestaurantRepository repository) : IWaiterService
{
    public async Task<WaiterSession> GetSessionAsync(Guid userId, CancellationToken cancellationToken) =>
        userId == Guid.Empty
            ? throw new BusinessAccessDeniedException()
            : await repository.GetWaiterSessionAsync(userId, cancellationToken) ?? throw new BusinessAccessDeniedException();

    public async Task<IReadOnlyList<RestaurantMenuItemResponse>> GetMenuAsync(Guid userId, CancellationToken cancellationToken)
    {
        var session = await GetSessionAsync(userId, cancellationToken);
        return await repository.GetMenuAsync(session.BusinessId, userId, cancellationToken);
    }

    /// <summary>Sus comandas abiertas y las de las últimas 18 horas.</summary>
    public async Task<IReadOnlyList<RestaurantOrderResponse>> GetOrdersAsync(Guid userId, CancellationToken cancellationToken)
    {
        var session = await GetSessionAsync(userId, cancellationToken);
        return await repository.GetWaiterOrdersAsync(session.BusinessId, session.WaiterId,
            DateTimeOffset.UtcNow.AddHours(-18), cancellationToken);
    }

    public async Task<RestaurantOrderResponse> CreateOrderAsync(Guid userId, UpdateRestaurantOrderCommand command,
        Guid clientRequestId, CancellationToken cancellationToken)
    {
        if (clientRequestId == Guid.Empty)
            throw new Businesses.BusinessValidationException("El identificador de solicitud es obligatorio.");
        var normalized = RestaurantService.NormalizeOrder(command);
        var session = await GetSessionAsync(userId, cancellationToken);
        // El mesero siempre queda como el que tomó la comanda y no puede dar descuentos.
        return await repository.CreateOrderAsync(session.BusinessId, userId,
            new CreateRestaurantOrderCommand(clientRequestId, normalized.TableName, session.WaiterId,
                normalized.KitchenNote, 0m, normalized.Items),
            cancellationToken);
    }

    public async Task<RestaurantOrderResponse> UpdateOrderAsync(Guid userId, Guid orderId,
        UpdateRestaurantOrderCommand command, CancellationToken cancellationToken)
    {
        var normalized = RestaurantService.NormalizeOrder(command);
        var session = await GetSessionAsync(userId, cancellationToken);
        return await repository.UpdateOrderAsync(session.BusinessId, userId, orderId, normalized,
            session.WaiterId, cancellationToken);
    }

    public Task<RestaurantOrderResponse> CancelOrderAsync(Guid userId, Guid orderId, CancellationToken cancellationToken) =>
        ChangeAsync(userId, orderId, "cancelled", cancellationToken);

    public Task<RestaurantOrderResponse> MarkServedAsync(Guid userId, Guid orderId, CancellationToken cancellationToken) =>
        ChangeAsync(userId, orderId, "delivered", cancellationToken);

    /// <summary>
    /// El mesero cobra la comanda completa en efectivo o transferencia,
    /// solo si el restaurante se lo permite; si no, se cobra en caja.
    /// </summary>
    public async Task<RestaurantOrderResponse> CheckoutAsync(Guid userId, Guid orderId,
        WaiterCheckoutCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (orderId == Guid.Empty)
            throw new Businesses.BusinessValidationException("La comanda no es válida.");
        if (command.Method is not ("cash" or "transfer"))
            throw new Businesses.BusinessValidationException("El mesero solo puede cobrar en efectivo o transferencia.");
        var reference = string.IsNullOrWhiteSpace(command.Reference) ? null : command.Reference.Trim();
        if (reference?.Length > 250)
            throw new Businesses.BusinessValidationException("La referencia del pago no puede superar 250 caracteres.");

        var session = await GetSessionAsync(userId, cancellationToken);
        if (!session.CanCharge)
            throw new Businesses.BusinessValidationException("En este restaurante se cobra en caja.");

        // El importe lo pone el repositorio con el total real de la comanda.
        return await repository.CheckoutAsync(session.BusinessId, userId, orderId,
            new CheckoutRestaurantOrderCommand([new CreateRestaurantPaymentCommand(command.Method, 0m, reference)]),
            session.WaiterId, cancellationToken);
    }

    private async Task<RestaurantOrderResponse> ChangeAsync(Guid userId, Guid orderId, string status,
        CancellationToken cancellationToken)
    {
        var session = await GetSessionAsync(userId, cancellationToken);
        return await repository.ChangeOrderStatusAsync(session.BusinessId, userId, orderId, status,
            session.WaiterId, cancellationToken);
    }
}
