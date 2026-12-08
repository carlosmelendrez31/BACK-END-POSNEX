
using Posnex.BLL.Businesses;

namespace Posnex.BLL.Restaurant;

public sealed class RestaurantService(
    IRestaurantRepository restaurantRepository,
    IWaiterAccountService waiterAccounts) : IRestaurantService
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

    public async Task<WaiterResponse> CreateWaiterAsync(
        Guid businessId,
        Guid userId,
        CreateWaiterCommand command,
        CancellationToken cancellationToken)
    {
        ValidateIds(businessId, userId);
        ArgumentNullException.ThrowIfNull(command);

        ValidateWaiter(command.Name, command.Phone);
        var username = WaiterAccounts.NormalizeUsername(command.Username);
        var password = string.IsNullOrEmpty(command.Password) ? null : command.Password;
        if (username is null != password is null)
            throw new BusinessValidationException(
                "Para que el mesero pueda entrar escribe su usuario y su contraseña.");

        await restaurantRepository.EnsureManagerAccessAsync(businessId, userId, cancellationToken);
        var normalized = command with
        {
            Name = command.Name.Trim(),
            Phone = Normalize(command.Phone),
            Username = username,
            Password = null
        };

        Guid? account = username is null
            ? null
            : await waiterAccounts.CreateAsync(username, password!, cancellationToken);
        try
        {
            return await restaurantRepository.CreateWaiterAsync(
                businessId, userId, normalized, account, cancellationToken);
        }
        catch when (account is not null)
        {
            // Sin mesero guardado no debe quedar una cuenta suelta.
            await waiterAccounts.DeleteAsync(account.Value, CancellationToken.None);
            throw;
        }
    }

    public async Task<WaiterResponse> UpdateWaiterAsync(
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
        var username = WaiterAccounts.NormalizeUsername(command.Username);
        var password = string.IsNullOrEmpty(command.Password) ? null : command.Password;

        await restaurantRepository.EnsureManagerAccessAsync(businessId, userId, cancellationToken);
        var current = await restaurantRepository.FindWaiterAsync(businessId, waiterId, cancellationToken)
            ?? throw new BusinessValidationException("El mesero no existe en este negocio.");

        Guid? newAccount = null;
        if (current.UserId is { } accountId)
        {
            if (username is not null && username != current.Username)
                await waiterAccounts.RenameAsync(accountId, username, cancellationToken);
            if (password is not null)
                await waiterAccounts.SetPasswordAsync(accountId, password, cancellationToken);
            if (command.IsActive != current.IsActive)
                await waiterAccounts.SetActiveAsync(accountId, command.IsActive, cancellationToken);
        }
        else if (username is not null)
        {
            if (password is null)
                throw new BusinessValidationException("Escribe la contraseña con la que entrará el mesero.");
            newAccount = await waiterAccounts.CreateAsync(username, password, cancellationToken);
            if (!command.IsActive)
                await waiterAccounts.SetActiveAsync(newAccount.Value, false, cancellationToken);
        }

        var normalized = command with
        {
            Name = command.Name.Trim(),
            Phone = Normalize(command.Phone),
            Username = username ?? current.Username,
            Password = null
        };
        try
        {
            return await restaurantRepository.UpdateWaiterAsync(
                businessId, userId, waiterId, normalized, newAccount, cancellationToken);
        }
        catch when (newAccount is not null)
        {
            await waiterAccounts.DeleteAsync(newAccount.Value, CancellationToken.None);
            throw;
        }
    }

    public async Task DeleteWaiterAsync(
        Guid businessId,
        Guid userId,
        Guid waiterId,
        CancellationToken cancellationToken)
    {
        ValidateIds(businessId, userId);

        if (waiterId == Guid.Empty)
            throw new BusinessValidationException("El mesero no es válido.");

        await restaurantRepository.EnsureManagerAccessAsync(businessId, userId, cancellationToken);
        var current = await restaurantRepository.FindWaiterAsync(businessId, waiterId, cancellationToken);
        await restaurantRepository.DeleteWaiterAsync(
            businessId, userId, waiterId, cancellationToken);
        if (current?.UserId is { } accountId)
            await waiterAccounts.SetActiveAsync(accountId, false, cancellationToken);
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
            normalizedStatus, null, cancellationToken);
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
            command, null, cancellationToken);
    }

    public Task<RestaurantSettings> GetSettingsAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        ValidateIds(businessId, userId);
        return restaurantRepository.GetSettingsAsync(businessId, userId, cancellationToken);
    }

    public Task<RestaurantSettings> UpdateSettingsAsync(
        Guid businessId,
        Guid userId,
        RestaurantSettings settings,
        CancellationToken cancellationToken)
    {
        ValidateIds(businessId, userId);
        ArgumentNullException.ThrowIfNull(settings);
        return restaurantRepository.UpdateSettingsAsync(businessId, userId, settings, cancellationToken);
    }

    public Task<RestaurantOrderResponse> UpdateOrderAsync(
        Guid businessId,
        Guid userId,
        Guid orderId,
        UpdateRestaurantOrderCommand command,
        CancellationToken cancellationToken)
    {
        ValidateIds(businessId, userId);
        if (orderId == Guid.Empty)
            throw new BusinessValidationException("La comanda no es válida.");

        return restaurantRepository.UpdateOrderAsync(
            businessId, userId, orderId, NormalizeOrder(command), null, cancellationToken);
    }

    /// <summary>Mesa, nota y platillos de una comanda: mismas reglas al crearla y al editarla.</summary>
    internal static UpdateRestaurantOrderCommand NormalizeOrder(UpdateRestaurantOrderCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (string.IsNullOrWhiteSpace(command.TableName) ||
            command.TableName.Trim().Length > 40)
            throw new BusinessValidationException(
                "La mesa es obligatoria y no puede superar 40 caracteres.");

        if (command.KitchenNote?.Length > 500)
            throw new BusinessValidationException(
                "La nota de cocina no puede superar 500 caracteres.");

        if (command.Items is null || command.Items.Count == 0)
            throw new BusinessValidationException(
                "Agrega al menos un producto a la comanda.");

        if (command.Items.Any(item =>
                item.ProductId == Guid.Empty || item.Quantity is <= 0 or > 99))
            throw new BusinessValidationException(
                "Los productos y cantidades de la comanda no son válidos.");

        if (command.Items.GroupBy(item => item.ProductId)
            .Any(group => group.Count() > 1))
            throw new BusinessValidationException(
                "No repitas productos en la comanda; combina sus cantidades.");

        return command with
        {
            TableName = command.TableName.Trim(),
            KitchenNote = Normalize(command.KitchenNote)
        };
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
