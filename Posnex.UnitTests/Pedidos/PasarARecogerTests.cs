using NSubstitute;
using Posnex.BLL.Catalog;
using Posnex.BLL.CustomerOrders;
using Posnex.BLL.Notifications;
using Posnex.Entities;

namespace Posnex.UnitTests.Pedidos;

/// <summary>El cliente puede pasar a recoger su pedido en lugar de pedir envío.</summary>
[TestFixture]
public class PasarARecogerTests
{
    private const string Codigo = "abcdefghjkmn";
    private const string Local = "Av. Juárez 15, Centro, Navojoa";
    private readonly Guid dueno = Guid.NewGuid();
    private ICustomerOrderRepository repositorio = null!;
    private CustomerOrderService servicio = null!;
    private Business negocio = null!;
    private Product taco = null!;

    [SetUp]
    public void Preparar()
    {
        repositorio = Substitute.For<ICustomerOrderRepository>();
        servicio = new CustomerOrderService(repositorio, Substitute.For<INotificationPublisher>());
        negocio = new Business(Guid.NewGuid(), "Tacos Don Beto", BusinessType.Restaurant, "#000000", "#FFFFFF", null, Datos.Ahora);
        taco = Datos.Producto(precio: 28m);
        repositorio.GetBusinessByCodeAsync(Codigo, Arg.Any<CancellationToken>()).Returns(negocio);
        repositorio.GetOwnedBusinessAsync(negocio.Id, dueno, Arg.Any<CancellationToken>()).Returns(negocio);
        repositorio.CreateAsync(negocio.Id, Arg.Any<CreateGuestOrderCommand>(), Arg.Any<TransferAccount?>(),
                Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(PedidoParaRecoger());
    }

    private Order PedidoParaRecoger()
    {
        var pedido = Order.CreateGuest(Guid.NewGuid(), negocio.Id, "P-20261207-ABC123", "Ana", "6441234567",
            null, null, Datos.Ahora, null, Local);
        pedido.AddGuestItem(taco, 1);
        return pedido;
    }

    private CreateGuestOrderCommand ParaRecoger(DeliveryAddress? direccion = null) =>
        new(Guid.NewGuid(), "Ana", "6441234567", direccion, null, [new GuestOrderItemCommand(taco.Id, 1)],
            OnlinePayment.Cash, Fulfillment.Pickup);

    [Test]
    public async Task Sin_direccion_se_guarda_con_la_direccion_del_negocio()
    {
        negocio.UpdatePickupSettings(true, Local, Datos.Ahora);

        await servicio.CreateAsync(Codigo, ParaRecoger(), CancellationToken.None);

        await repositorio.Received(1).CreateAsync(negocio.Id,
            Arg.Is<CreateGuestOrderCommand>(c => c.Address == null && c.Fulfillment == Fulfillment.Pickup),
            null, Local, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Si_manda_direccion_se_descarta()
    {
        negocio.UpdatePickupSettings(true, Local, Datos.Ahora);

        await servicio.CreateAsync(Codigo, ParaRecoger(Datos.Direccion()), CancellationToken.None);

        await repositorio.Received(1).CreateAsync(negocio.Id, Arg.Is<CreateGuestOrderCommand>(c => c.Address == null),
            null, Local, Arg.Any<CancellationToken>());
    }

    [Test]
    public void Si_el_negocio_no_ofrece_recoger_no_deja_pedir_asi()
    {
        Assert.ThrowsAsync<CatalogValidationException>(() => servicio.CreateAsync(Codigo, ParaRecoger(), CancellationToken.None));
        repositorio.DidNotReceiveWithAnyArgs().CreateAsync(default, default!, default, default, default);
    }

    [Test]
    public void El_envio_a_domicilio_sigue_pidiendo_direccion()
    {
        var sinDireccion = new CreateGuestOrderCommand(Guid.NewGuid(), "Ana", "6441234567", null, null,
            [new GuestOrderItemCommand(taco.Id, 1)]);

        Assert.ThrowsAsync<CatalogValidationException>(() => servicio.CreateAsync(Codigo, sinDireccion, CancellationToken.None));
    }

    [Test]
    public void Rechaza_una_forma_de_entrega_desconocida()
    {
        var raro = ParaRecoger() with { Fulfillment = "dron" };

        Assert.ThrowsAsync<CatalogValidationException>(() => servicio.CreateAsync(Codigo, raro, CancellationToken.None));
    }

    [Test]
    public async Task El_negocio_activa_recoger_con_su_direccion()
    {
        await servicio.UpdatePaymentSettingsAsync(negocio.Id, dueno,
            new UpdatePaymentSettingsCommand(false, null, null, null, true, "  " + Local + " "), CancellationToken.None);

        Assert.That(negocio.AcceptsPickup, Is.True);
        Assert.That(negocio.PickupAddress, Is.EqualTo(Local));
    }

    [Test]
    public void No_puede_activar_recoger_sin_direccion()
    {
        Assert.ThrowsAsync<CatalogValidationException>(() => servicio.UpdatePaymentSettingsAsync(negocio.Id, dueno,
            new UpdatePaymentSettingsCommand(false, null, null, null, true, " "), CancellationToken.None));
        Assert.That(negocio.AcceptsPickup, Is.False);
    }

    [Test]
    public async Task Un_cliente_viejo_que_no_manda_recoger_no_lo_apaga()
    {
        negocio.UpdatePickupSettings(true, Local, Datos.Ahora);

        await servicio.UpdatePaymentSettingsAsync(negocio.Id, dueno,
            new UpdatePaymentSettingsCommand(false, null, null, null), CancellationToken.None);

        Assert.That(negocio.AcceptsPickup, Is.True);
    }

    [Test]
    public void Un_pedido_para_recoger_no_tiene_repartidor()
    {
        var pedido = PedidoParaRecoger();

        Assert.That(pedido.Fulfillment, Is.EqualTo(Fulfillment.Pickup));
        Assert.That(pedido.PickupAddress, Is.EqualTo(Local));
        Assert.That(SimulatedDelivery.For(pedido, Datos.Ahora.AddMinutes(30)), Is.Null);
    }
}
