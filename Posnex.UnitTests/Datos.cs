using Posnex.Entities;

namespace Posnex.UnitTests;

/// <summary>Objetos de prueba. Ninguna prueba toca la base de datos ni la red.</summary>
internal static class Datos
{
    public static readonly DateTimeOffset Ahora = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    public static Product Producto(int existencias = 10, decimal precio = 25m, bool controlaExistencias = true) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Taco de asada", "POSNEX", "TACO-1", null,
            12m, precio, existencias, 2, null, Ahora, trackStock: controlaExistencias);

    public static DeliveryAddress Direccion(double? latitud = 27.4863, double? longitud = -109.9408) =>
        new("  Calle Colima 120  ", "Centro", "Ciudad Obregón", "Sonora", "85000", "", latitud, longitud, null);

    public static Order PedidoDeInvitado(params (Product Producto, int Cantidad)[] lineas)
    {
        var pedido = Order.CreateGuest(Guid.NewGuid(), Guid.NewGuid(), "PED-1", "Ana", "6441234567", Direccion(), null, Ahora);
        foreach (var (producto, cantidad) in lineas) pedido.AddGuestItem(producto, cantidad);
        return pedido;
    }
}
