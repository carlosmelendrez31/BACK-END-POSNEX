using Posnex.Entities;

namespace Posnex.UnitTests.Entidades;

[TestFixture]
public class PedidoTests
{
    private static Order Venta(decimal total = 100m, decimal descuento = 0m) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "sale", total, null, null, "online", Datos.Ahora,
            subtotal: total + descuento, discount: descuento);

    [Test]
    public void El_total_debe_ser_el_subtotal_menos_el_descuento()
    {
        Assert.Throws<ArgumentException>(() =>
            new Order(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "sale", 90m, null, null, "online", Datos.Ahora,
                subtotal: 100m, discount: 5m));
    }

    [Test]
    public void El_descuento_no_puede_ser_mayor_que_el_subtotal()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Order(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "sale", 0m, null, null, "online", Datos.Ahora,
                subtotal: 50m, discount: 60m));
    }

    [Test]
    public void Una_comanda_de_restaurante_necesita_mesa()
    {
        Assert.Throws<ArgumentException>(() =>
            new Order(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "restaurant", 100m, null, null, "online", Datos.Ahora,
                waiterId: Guid.NewGuid(), waiterName: "Luis"));
    }

    [Test]
    public void Los_productos_del_invitado_suman_el_total()
    {
        var pedido = Datos.PedidoDeInvitado((Datos.Producto(precio: 28m), 2), (Datos.Producto(precio: 30m), 1));

        Assert.Multiple(() =>
        {
            Assert.That(pedido.Total, Is.EqualTo(86m));
            Assert.That(pedido.Status, Is.EqualTo("pending"));
            Assert.That(pedido.GuestToken, Is.Not.Null);
        });
    }

    [Test]
    public void Aceptar_un_pedido_pendiente_lo_confirma_y_guarda_la_hora()
    {
        var pedido = Datos.PedidoDeInvitado((Datos.Producto(), 1));

        pedido.Accept(Datos.Ahora);

        Assert.Multiple(() =>
        {
            Assert.That(pedido.Status, Is.EqualTo("confirmed"));
            Assert.That(pedido.AcceptedAt, Is.EqualTo(Datos.Ahora));
        });
    }

    [Test]
    public void No_se_puede_aceptar_dos_veces()
    {
        var pedido = Datos.PedidoDeInvitado((Datos.Producto(), 1));
        pedido.Accept(Datos.Ahora);

        Assert.Throws<InvalidOperationException>(() => pedido.Accept(Datos.Ahora));
    }

    [Test]
    public void Los_pagos_no_pueden_superar_el_total()
    {
        var venta = Venta(total: 100m);
        venta.AddPayment(new OrderPayment(venta.Id, "cash", 60m, null, Datos.Ahora));

        Assert.Throws<InvalidOperationException>(() =>
            venta.AddPayment(new OrderPayment(venta.Id, "card", 50m, null, Datos.Ahora)));
    }

    [Test]
    public void Una_venta_queda_pagada_cuando_los_pagos_cubren_el_total()
    {
        var venta = Venta(total: 100m);
        venta.AddPayment(new OrderPayment(venta.Id, "cash", 60m, null, Datos.Ahora));
        venta.AddPayment(new OrderPayment(venta.Id, "transfer", 40m, "SPEI-123", Datos.Ahora));

        Assert.That(venta.HasBeenPaid(), Is.True);
    }

    [Test]
    public void Un_pedido_terminado_ya_no_cambia_de_estado()
    {
        var venta = Venta();
        venta.ChangeStatus("completed", Datos.Ahora);

        Assert.Throws<InvalidOperationException>(() => venta.ChangeStatus("cancelled", Datos.Ahora));
    }

    [TestCase("bitcoin")]
    [TestCase("")]
    public void Solo_acepta_efectivo_tarjeta_o_transferencia(string metodo)
    {
        Assert.Throws<ArgumentException>(() => new OrderPayment(Guid.NewGuid(), metodo, 10m, null, Datos.Ahora));
    }
}
