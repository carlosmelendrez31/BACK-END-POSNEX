using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Posnex.BLL.Observability;

/// <summary>
/// Trazas y métricas propias de POSNEX. OpenTelemetry las recoge por nombre en Program.cs.
/// Nunca se etiquetan nombres, teléfonos ni direcciones de clientes.
/// </summary>
public static class PosnexTelemetry
{
    public const string Name = "Posnex";

    public static readonly ActivitySource Source = new(Name);

    private static readonly Meter Meter = new(Name);

    public static readonly Counter<long> GuestOrders = Meter.CreateCounter<long>(
        "posnex.pedidos.creados", "{pedido}", "Pedidos que llegan por el link público, nuevos o reintentos.");

    public static readonly Counter<long> Sales = Meter.CreateCounter<long>(
        "posnex.ventas.registradas", "{venta}", "Ventas cobradas en el punto de venta.");

    public static readonly Histogram<double> SaleAmount = Meter.CreateHistogram<double>(
        "posnex.ventas.importe", "MXN", "Importe de cada venta cobrada.");

    public static readonly Counter<long> RejectedRequests = Meter.CreateCounter<long>(
        "posnex.peticiones.rechazadas", "{peticion}", "Peticiones frenadas por el límite de uso.");
}
