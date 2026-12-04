
using Posnex.Entities;

namespace Posnex.BLL.Sales;

public sealed record CreateSaleItemCommand(
    Guid ProductId,
    int Quantity);

public sealed record CreateSalePaymentCommand(
    string Method,
    decimal Amount,
    string? Reference);

public sealed record CreateSaleCommand(
    Guid ClientRequestId,
    decimal Discount,
    string? CustomerName,
    string? CustomerPhone,
    IReadOnlyList<CreateSaleItemCommand> Items,
    IReadOnlyList<CreateSalePaymentCommand> Payments);

public interface ISaleRepository
{
    Task<Order> CreateAsync(
        Guid businessId,
        Guid userId,
        CreateSaleCommand command,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Order>> ListAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);
}

public interface ISaleService
{
    Task<Order> CreateAsync(
        Guid businessId,
        Guid userId,
        CreateSaleCommand command,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Order>> ListAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken);
}
