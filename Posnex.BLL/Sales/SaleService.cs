using Posnex.BLL.Businesses;
using Posnex.BLL.Observability;
using Posnex.Entities;

namespace Posnex.BLL.Sales;

public sealed class SaleService(ISaleRepository repository) : ISaleService
{
    private const decimal MaxDatabaseAmount = 9_999_999_999.99m;

    public async Task<Order> CreateAsync(
        Guid businessId,
        Guid userId,
        CreateSaleCommand command,
        CancellationToken cancellationToken)
    {
        Validate(businessId, userId, command);

        var normalizedCommand = command with
        {
            CustomerName = NormalizeOptionalText(command.CustomerName),
            CustomerPhone = NormalizeOptionalText(command.CustomerPhone),

            Payments = command.Payments
                .Select(payment => payment with
                {
                    Method = payment.Method.Trim().ToLowerInvariant(),
                    Reference = NormalizeOptionalText(payment.Reference)
                })
                .ToList()
        };

        using var activity = PosnexTelemetry.Source.StartActivity("venta.registrar");
        activity?.SetTag("posnex.negocio.id", businessId);
        var sale = await repository.CreateAsync(
            businessId,
            userId,
            normalizedCommand,
            cancellationToken);

        var methods = normalizedCommand.Payments.Select(payment => payment.Method).Distinct().ToList();
        var method = methods.Count == 1 ? methods[0] : "mixto";
        activity?.SetTag("posnex.venta.id", sale.Id);
        activity?.SetTag("posnex.venta.total", sale.Total);
        activity?.SetTag("posnex.venta.metodo_pago", method);
        var tag = new KeyValuePair<string, object?>("metodo_pago", method);
        PosnexTelemetry.Sales.Add(1, tag);
        PosnexTelemetry.SaleAmount.Record((double)sale.Total, tag);
        return sale;
    }

    public async Task<IReadOnlyList<Order>> ListAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (businessId == Guid.Empty)
            throw new BusinessValidationException(
                "El negocio es obligatorio.");

        if (userId == Guid.Empty)
            throw new BusinessValidationException(
                "El usuario no es válido.");

        return await repository.ListAsync(
            businessId,
            userId,
            cancellationToken);
    }

    private static void Validate(
        Guid businessId,
        Guid userId,
        CreateSaleCommand command)
    {
        if (businessId == Guid.Empty)
            throw new BusinessValidationException(
                "El negocio es obligatorio.");

        if (userId == Guid.Empty)
            throw new BusinessValidationException(
                "El usuario no es válido.");

        if (command is null)
            throw new BusinessValidationException(
                "La información de la venta es obligatoria.");

        if (command.ClientRequestId == Guid.Empty)
            throw new BusinessValidationException(
                "El identificador de solicitud es obligatorio.");

        if (command.Discount < 0 ||
            command.Discount > MaxDatabaseAmount ||
            !HasTwoDecimalPlaces(command.Discount))
        {
            throw new BusinessValidationException(
                "El descuento debe ser un importe válido con máximo dos decimales.");
        }

        ValidateOptionalText(command.CustomerName, 120, "El nombre del cliente");
        ValidateOptionalText(command.CustomerPhone, 32, "El teléfono del cliente");

        if (command.Items is null || command.Items.Count == 0)
            throw new BusinessValidationException(
                "La venta debe contener al menos un producto.");

        if (command.Items.Any(item =>
            item is null ||
            item.ProductId == Guid.Empty ||
            item.Quantity <= 0))
        {
            throw new BusinessValidationException(
                "Los productos o sus cantidades no son válidos.");
        }

        if (command.Items
            .GroupBy(item => item.ProductId)
            .Any(group => group.Count() > 1))
        {
            throw new BusinessValidationException(
                "No repitas productos en la venta; consolida sus cantidades.");
        }

        if (command.Payments is null || command.Payments.Count == 0)
            throw new BusinessValidationException(
                "Debes registrar al menos un método de pago.");

        decimal paymentTotal = 0m;

        foreach (var payment in command.Payments)
        {
            if (payment is null ||
                string.IsNullOrWhiteSpace(payment.Method))
            {
                throw new BusinessValidationException(
                    "El método de pago es obligatorio.");
            }

            var method = payment.Method.Trim().ToLowerInvariant();

            if (method is not ("cash" or "card" or "transfer"))
                throw new BusinessValidationException(
                    "Método de pago no válido. Usa cash, card o transfer.");

            if (payment.Amount <= 0 ||
                payment.Amount > MaxDatabaseAmount ||
                !HasTwoDecimalPlaces(payment.Amount))
            {
                throw new BusinessValidationException(
                    "El importe de cada pago debe ser mayor que cero y tener máximo dos decimales.");
            }

            paymentTotal += payment.Amount;

            if (paymentTotal > MaxDatabaseAmount)
                throw new BusinessValidationException(
                    "El importe total de los pagos excede el límite permitido.");

            if (payment.Reference?.Length > 2048)
                throw new BusinessValidationException(
                    "La referencia del pago no puede superar los 2048 caracteres.");
        }
    }

    private static bool HasTwoDecimalPlaces(decimal amount)
    {
        return decimal.Round(amount, 2) == amount;
    }

    private static string? NormalizeOptionalText(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }

    private static void ValidateOptionalText(
        string? value,
        int maxLength,
        string fieldName)
    {
        if (value is not null &&
            value.Trim().Length > maxLength)
        {
            throw new BusinessValidationException(
                $"{fieldName} no puede superar los {maxLength} caracteres.");
        }
    }
}
