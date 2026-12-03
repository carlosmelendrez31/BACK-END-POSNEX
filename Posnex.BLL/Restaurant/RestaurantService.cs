
using Posnex.BLL.Businesses;

namespace Posnex.BLL.Restaurant;

public sealed class RestaurantService(
    IRestaurantRepository restaurantRepository) : IRestaurantService
{
    public Task<IReadOnlyList<RestaurantMenuItemResponse>> GetMenuAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        ValidateIds(businessId, userId);

        return restaurantRepository.GetMenuAsync(
            businessId, userId, cancellationToken);
    }

    public Task<IReadOnlyList<WaiterResponse>> GetWaitersAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        ValidateIds(businessId, userId);

        return restaurantRepository.GetWaitersAsync(
            businessId, userId, cancellationToken);
    }

    public Task<WaiterResponse> CreateWaiterAsync(
        Guid businessId,
        Guid userId,
        CreateWaiterCommand command,
        CancellationToken cancellationToken)
    {
        ValidateIds(businessId, userId);
        ArgumentNullException.ThrowIfNull(command);

        ValidateWaiter(command.Name, command.Phone);

        return restaurantRepository.CreateWaiterAsync(
            businessId, userId,
            command with
            {
                Name = command.Name.Trim(),
                Phone = Normalize(command.Phone)
            },
            cancellationToken);
    }

    public Task<WaiterResponse> UpdateWaiterAsync(
        Guid businessId,
        Guid userId,
        Guid waiterId,
        UpdateWaiterCommand command,
        CancellationToken cancellationToken)
    {
        ValidateIds(businessId, userId);

        if (waiterId == Guid.Empty)
            throw new BusinessValidationException("El mesero no es válido.");

        ArgumentNullException.ThrowIfNull(command);
        ValidateWaiter(command.Name, command.Phone);

        return restaurantRepository.UpdateWaiterAsync(
            businessId, userId, waiterId,
            command with
            {
                Name = command.Name.Trim(),
                Phone = Normalize(command.Phone)
            },
            cancellationToken);
    }

    public Task DeleteWaiterAsync(
        Guid businessId,
        Guid userId,
        Guid waiterId,
        CancellationToken cancellationToken)
    {
        ValidateIds(businessId, userId);

        if (waiterId == Guid.Empty)
            throw new BusinessValidationException("El mesero no es válido.");

        return restaurantRepository.DeleteWaiterAsync(
            businessId, userId, waiterId, cancellationToken);
    }

    public Task<IReadOnlyList<RestaurantOrderResponse>> GetOrdersAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        ValidateIds(businessId, userId);

        return restaurantRepository.GetOrdersAsync(
            businessId, userId, cancellationToken);
    }

    public Task<RestaurantOrderResponse> CreateOrderAsync(
        Guid businessId,
        Guid userId,
        CreateRestaurantOrderCommand command,
        CancellationToken cancellationToken)
    {
        ValidateIds(businessId, userId);
        ArgumentNullException.ThrowIfNull(command);

        if (command.ClientRequestId == Guid.Empty)
            throw new BusinessValidationException(
                "El identificador de solicitud es obligatorio.");

        if (string.IsNullOrWhiteSpace(command.TableName) ||
            command.TableName.Trim().Length > 40)
            throw new BusinessValidationException(
                "La mesa es obligatoria y no puede superar 40 caracteres.");

        if (command.WaiterId == Guid.Empty)
            throw new BusinessValidationException("Selecciona un mesero.");

        if (command.KitchenNote?.Length > 500)
            throw new BusinessValidationException(
                "La nota de cocina no puede superar 500 caracteres.");

        if (command.Discount < 0)
            throw new BusinessValidationException(
                "El descuento no puede ser negativo.");

        if (decimal.Round(command.Discount, 2) != command.Discount)
            throw new BusinessValidationException(
                "El descuento admite como máximo dos decimales.");

        if (command.Items is null || command.Items.Count == 0)
            throw new BusinessValidationException(
                "Agrega al menos un producto a la comanda.");

        if (command.Items.Any(item =>
                item.ProductId == Guid.Empty || item.Quantity <= 0))
            throw new BusinessValidationException(
                "Los productos y cantidades de la comanda no son válidos.");

        if (command.Items.GroupBy(item => item.ProductId)
            .Any(group => group.Count() > 1))
            throw new BusinessValidationException(
                "No repitas productos en la comanda; combina sus cantidades.");

        return restaurantRepository.CreateOrderAsync(
            businessId,
            userId,
            command with
            {
                TableName = command.TableName.Trim(),
                KitchenNote = Normalize(command.KitchenNote)
            },
            cancellationToken);
    }

    public Task<RestaurantOrderResponse> ChangeOrderStatusAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        string status,
        CancellationToken cancellationToken)
    {
        ValidateIds(businessId, userId);

        if (orderId == Guid.Empty)
            throw new BusinessValidationException("El pedido no es válido.");

        var normalizedStatus = status?.Trim().ToLowerInvariant();

        if (normalizedStatus is not (
            "preparing" or "ready" or "delivered" or "cancelled"))
            throw new BusinessValidationException(
                "El estado solicitado no es válido.");

        return restaurantRepository.ChangeOrderStatusAsync(
            businessId, userId, orderId,
            normalizedStatus, cancellationToken);
    }

    public Task<RestaurantOrderResponse> CheckoutAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        CheckoutRestaurantOrderCommand command,
        CancellationToken cancellationToken)
    {
        ValidateIds(businessId, userId);

        if (orderId == Guid.Empty)
            throw new BusinessValidationException("El pedido no es válido.");

        ArgumentNullException.ThrowIfNull(command);

        if (command.Payments is null || command.Payments.Count == 0)
            throw new BusinessValidationException(
                "Registra al menos un método de pago.");

        foreach (var payment in command.Payments)
        {
            if (payment.Method is not ("cash" or "card" or "transfer"))
                throw new BusinessValidationException(
                    "El método de pago no es válido.");

            if (payment.Amount <= 0 ||
                decimal.Round(payment.Amount, 2) != payment.Amount)
                throw new BusinessValidationException(
                    "El importe del pago debe ser mayor que cero y tener máximo dos decimales.");

            if (payment.Reference?.Length > 250)
                throw new BusinessValidationException(
                    "La referencia del pago no puede superar 250 caracteres.");
        }

        return restaurantRepository.CheckoutAsync(
            businessId, userId, orderId,
            command, cancellationToken);
    }

    private static void ValidateIds(Guid businessId, Guid userId)
    {
        if (businessId == Guid.Empty)
            throw new BusinessValidationException("El negocio no es válido.");

        if (userId == Guid.Empty)
            throw new BusinessValidationException("El usuario no es válido.");
    }

    private static void ValidateWaiter(string name, string? phone)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 120)
            throw new BusinessValidationException(
                "El nombre del mesero es obligatorio y admite máximo 120 caracteres.");

        if (phone?.Trim().Length > 32)
            throw new BusinessValidationException(
                "El teléfono no puede superar 32 caracteres.");
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
