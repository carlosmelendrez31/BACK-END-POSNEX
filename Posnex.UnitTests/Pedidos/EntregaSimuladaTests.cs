using Posnex.BLL.CustomerOrders;

namespace Posnex.UnitTests.Pedidos;

[TestFixture]
public class EntregaSimuladaTests
{
    [Test]
    public void Sin_aceptar_no_hay_entrega()
    {
        var pedido = Datos.PedidoDeInvitado((Datos.Producto(), 1));

        Assert.That(SimulatedDelivery.For(pedido, Datos.Ahora), Is.Null);
    }

    [TestCase(5, "searching")]
    [TestCase(20, "assigned")]
    [TestCase(60, "on_the_way")]
    [TestCase(200, "arriving")]
    public void La_etapa_avanza_con_el_tiempo_desde_que_se_acepto(int segundos, string etapa)
    {
        var pedido = Datos.PedidoDeInvitado((Datos.Producto(), 1));
        pedido.Accept(Datos.Ahora);

        var entrega = SimulatedDelivery.For(pedido, Datos.Ahora.AddSeconds(segundos));

        Assert.That(entrega!.Stage, Is.EqualTo(etapa));
    }

    [Test]
    public void En_camino_el_avance_queda_entre_cero_y_uno()
    {
        var pedido = Datos.PedidoDeInvitado((Datos.Producto(), 1));
        pedido.Accept(Datos.Ahora);

        var entrega = SimulatedDelivery.For(pedido, Datos.Ahora.AddSeconds(87.5));

        Assert.That(entrega!.Progress, Is.EqualTo(0.5).Within(0.001));
    }

    [Test]
    public void Un_pedido_entregado_muestra_la_entrega_completa()
    {
        var pedido = Datos.PedidoDeInvitado((Datos.Producto(), 1));
        pedido.Accept(Datos.Ahora);
        pedido.ChangeStatus("completed", Datos.Ahora);

        Assert.That(SimulatedDelivery.For(pedido, Datos.Ahora), Is.EqualTo(new SimulatedDelivery("delivered", 1)));
    }
}
