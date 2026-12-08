using Posnex.Entities;

namespace Posnex.BLL.CustomerOrders;

/// <summary>
/// Entrega de demostración. Se calcula con la hora en que el negocio aceptó el pedido:
/// no llama a Uber Direct, no guarda nada y no cambia el estado real del pedido.
/// </summary>
/// <param name="Progress">Avance del repartidor hacia el cliente, de 0 a 1.</param>
public sealed record SimulatedDelivery(string Stage, double Progress)
{
    private const int AssignedAfterSeconds = 15;
    private const int OnTheWayAfterSeconds = 35;
    private const int ArrivingAfterSeconds = 140;

    public static SimulatedDelivery? For(Order order, DateTimeOffset now)
    {
        // Quien pasa a recoger no tiene repartidor.
        if (order.Fulfillment == Fulfillment.Pickup) return null;
        if (order.AcceptedAt is not { } acceptedAt || order.Status == "cancelled") return null;
        if (order.Status == "completed") return new("delivered", 1);
        var seconds = (now - acceptedAt).TotalSeconds;
        return seconds switch
        {
            < AssignedAfterSeconds => new("searching", 0),
            < OnTheWayAfterSeconds => new("assigned", 0),
            < ArrivingAfterSeconds => new("on_the_way",
                (seconds - OnTheWayAfterSeconds) / (ArrivingAfterSeconds - OnTheWayAfterSeconds)),
            _ => new("arriving", 1)
        };
    }
}
