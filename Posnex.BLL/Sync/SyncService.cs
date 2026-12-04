using Posnex.Entities;

namespace Posnex.BLL.Sync;

public sealed class SyncService(ISyncRepository repository) : ISyncService
{
    private const int MaxOrdersPerBatch = 100;
    private const int MaxItemsPerOrder = 100;
    private const int MaxQuantity = 1_000;
    private const decimal MaxUnitPrice = 99_999.99m;   // 100 * 1000 * 99,999.99 cabe en numeric(12,2)
    private static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(10);

    public async Task<IReadOnlyList<SyncOrderResult>> SyncOrdersAsync(
        Guid businessId, Guid userId, IReadOnlyList<SyncOrderCommand> orders, CancellationToken cancellationToken)
    {
        if (orders.Count is 0 or > MaxOrdersPerBatch)
            throw new SyncValidationException($"Envía entre 1 y {MaxOrdersPerBatch} pedidos por lote.");
        if (orders.Any(order => order.ClientRequestId == Guid.Empty))
            throw new SyncValidationException("Cada pedido necesita un clientRequestId.");

        var now = DateTimeOffset.UtcNow;
        var results = new SyncOrderResult?[orders.Count];
        var valid = new List<(int Index, SyncOrderCommand Command)>();

        // Un pedido inválido se rechaza solo a él; no bloquea el resto de la cola.
        for (var i = 0; i < orders.Count; i++)
        {
            var error = Validate(orders[i]);
            if (error is not null)
            {
                results[i] = new SyncOrderResult(orders[i].ClientRequestId, SyncOrderStatus.Rejected, null, error, []);
                continue;
            }

            // Reloj del dispositivo adelantado: se acota a la hora del servidor.
            var capturedAt = orders[i].CapturedAt > now + MaxClockSkew ? now : orders[i].CapturedAt;
            valid.Add((i, orders[i] with { CapturedAt = capturedAt }));
        }

        if (valid.Count > 0)
        {
            var synced = await repository.SyncOrdersAsync(
                businessId, userId, valid.Select(v => v.Command).ToArray(), cancellationToken);
            if (synced.Count != valid.Count)
                throw new InvalidOperationException("La BD devolvió un número de resultados distinto al enviado.");

            for (var k = 0; k < valid.Count; k++)
                results[valid[k].Index] = synced[k];
        }

        return results.Cast<SyncOrderResult>().ToArray();
    }

    private static string? Validate(SyncOrderCommand order)
    {
        if (!Enum.IsDefined(order.Kind))
            return "El tipo de pedido no es válido.";
        if (order.Items is null || order.Items.Count is 0 or > MaxItemsPerOrder)
            return $"El pedido debe tener entre 1 y {MaxItemsPerOrder} productos.";

        foreach (var item in order.Items)
        {
            if (item.ProductId == Guid.Empty)
                return "Hay un producto sin identificador.";
            if (item.Quantity is < 1 or > MaxQuantity)
                return $"La cantidad debe estar entre 1 y {MaxQuantity}.";
            if (item.UnitPrice is < 0 or > MaxUnitPrice || decimal.Round(item.UnitPrice, 2) != item.UnitPrice)
                return "El precio unitario no es válido.";
        }

        if (order.CashPayment is { } cash)
        {
            if (order.Kind != OrderKind.Sale)
                return "El cobro offline en efectivo solo está disponible para ventas de mostrador.";

            var subtotal = order.Items.Sum(item => item.Quantity * item.UnitPrice);
            if (cash.Amount <= 0 || cash.Discount < 0
                || decimal.Round(cash.Amount, 2) != cash.Amount
                || decimal.Round(cash.Discount, 2) != cash.Discount
                || subtotal - cash.Discount != cash.Amount)
                return "El efectivo y el descuento deben coincidir con el total de la venta.";
        }

        if (order.CustomerName?.Length > 120)
            return "El nombre del cliente excede 120 caracteres.";
        if (order.CustomerPhone?.Length > 32)
            return "El teléfono del cliente excede 32 caracteres.";

        if (order.Kind == OrderKind.Delivery &&
            (order.DropoffAddress is null
             || string.IsNullOrWhiteSpace(order.DropoffAddress.Street)
             || string.IsNullOrWhiteSpace(order.DropoffAddress.City)
             || string.IsNullOrWhiteSpace(order.CustomerPhone)))
            return "Un pedido a domicilio necesita dirección (calle y ciudad) y teléfono del cliente.";

        return null;
    }
}
