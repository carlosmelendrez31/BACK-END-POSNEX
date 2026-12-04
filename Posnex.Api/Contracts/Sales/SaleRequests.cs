
using Posnex.BLL.Businesses;
using Posnex.BLL.Sales;

namespace Posnex.Api.Contracts.Sales;

public sealed record CreateSaleRequest(
    Guid ClientRequestId,
    decimal Discount,
    string? CustomerName,
    string? CustomerPhone,
    IReadOnlyList<CreateSaleItemRequest> Items,
    IReadOnlyList<CreateSalePaymentRequest> Payments);

public sealed record CreateSaleItemRequest(
    Guid ProductId,
    int Quantity);

public sealed record CreateSalePaymentRequest(
    string Method,
    decimal Amount,
    string? Reference);

public sealed record SaleResponse(
    Guid Id,
    Guid BusinessId,
    Guid ClientRequestId,
    string Folio,
    string Kind,
    string Status,
    string Origin,
    bool HasConflict,
    decimal Subtotal,
    decimal Discount,
    decimal Total,
    string? CustomerName,
    string? CustomerPhone,
    DateTimeOffset CreatedAt,
    IReadOnlyList<SaleItemResponse> Items,
    IReadOnlyList<SalePaymentResponse> Payments)
{
    public static SaleResponse FromEntity(Posnex.Entities.Order order) =>
        new(
            order.Id,
            order.BusinessId,
            order.ClientRequestId,
            order.Folio,
            order.Kind,
            order.Status,
            order.Origin,
            order.HasConflict,
            order.Subtotal,
            order.Discount,
            order.Total,
            order.CustomerName,
            order.CustomerPhone,
            order.CapturedAt,
            order.Items.Select(item => new SaleItemResponse(
                item.ProductId,
                item.ProductName,
                item.Quantity,
                item.UnitPrice,
                item.LineTotal)).ToList(),
            order.Payments.Select(payment => new SalePaymentResponse(
                payment.Method,
                payment.Amount,
                payment.Reference)).ToList());
}

public sealed record SaleItemResponse(
    Guid ProductId,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal LineTotal);

public sealed record SalePaymentResponse(
    string Method,
    decimal Amount,
    string? Reference);

public static class SaleRequestMapping
{
    public static CreateSaleCommand ToCommand(this CreateSaleRequest request)
    {
        if (request is null)
            throw new BusinessValidationException(
                "La información de la venta es obligatoria.");

        if (request.Items is null)
            throw new BusinessValidationException(
                "La lista de productos es obligatoria.");

        if (request.Payments is null)
            throw new BusinessValidationException(
                "La lista de pagos es obligatoria.");

        return new CreateSaleCommand(
            request.ClientRequestId,
            request.Discount,
            request.CustomerName,
            request.CustomerPhone,
            request.Items.Select(item =>
            {
                if (item is null)
                    throw new BusinessValidationException(
                        "Hay un producto inválido en la venta.");

                return new CreateSaleItemCommand(
                    item.ProductId,
                    item.Quantity);
            }).ToList(),
            request.Payments.Select(payment =>
            {
                if (payment is null)
                    throw new BusinessValidationException(
                        "Hay un pago inválido en la venta.");

                return new CreateSalePaymentCommand(
                    payment.Method,
                    payment.Amount,
                    payment.Reference);
            }).ToList());
    }
}
