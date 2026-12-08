using NSubstitute;
using Posnex.BLL.Catalog;
using Posnex.BLL.CustomerOrders;
using Posnex.BLL.Notifications;
using Posnex.Entities;

namespace Posnex.UnitTests.Pedidos;

[TestFixture]
public class PedidoDeInvitadoServiceTests
{
    private const string Codigo = "abcdefghjkmn";
    private ICustomerOrderRepository repositorio = null!;
    private INotificationPublisher avisos = null!;
    private CustomerOrderService servicio = null!;
    private Business negocio = null!;
    private Product taco = null!;

    [SetUp]
    public void Preparar()
    {
        repositorio = Substitute.For<ICustomerOrderRepository>();
        avisos = Substitute.For<INotificationPublisher>();
        servicio = new CustomerOrderService(repositorio, avisos);
        negocio = new Business(Guid.NewGuid(), "Tacos Don Beto", BusinessType.Restaurant, "#000000", "#FFFFFF", null, Datos.Ahora);
        taco = Datos.Producto(precio: 28m);
        repositorio.GetBusinessByCodeAsync(Codigo, Arg.Any<CancellationToken>()).Returns(negocio);
    }

    private CreateGuestOrderCommand Pedido(int cantidad = 2, string telefono = "644 123 4567", DeliveryAddress? direccion = null, Guid? id = null) =>
        new(id ?? Guid.NewGuid(), "  Ana López ", telefono, direccion ?? Datos.Direccion(), null,
            [new GuestOrderItemCommand(taco.Id, cantidad)]);

    [Test]
    public async Task Un_pedido_nuevo_se_guarda_limpio_y_avisa_al_negocio()
    {
        var pedido = Pedido();
        repositorio.CreateAsync(negocio.Id, Arg.Any<CreateGuestOrderCommand>(), Arg.Any<TransferAccount?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Datos.PedidoDeInvitado((taco, 2)));

        var resultado = await servicio.CreateAsync(Codigo, pedido, CancellationToken.None);

        Assert.That(resultado.BusinessName, Is.EqualTo("Tacos Don Beto"));
        await repositorio.Received(1).CreateAsync(negocio.Id, Arg.Is<CreateGuestOrderCommand>(guardado =>
            guardado.CustomerName == "Ana López" && guardado.Address!.Street == "Calle Colima 120" && guardado.Address!.Country == "MX"),
            null, null, Arg.Any<CancellationToken>());
        avisos.Received(1).Publish(Arg.Is<PushNotification>(aviso =>
            aviso.OwnersOfBusinessId == negocio.Id && aviso.Title == "Nuevo pedido en Tacos Don Beto"
            && aviso.Body.StartsWith("2 productos") && !aviso.Data.Values.Contains("Ana López")));
    }

    [Test]
    public async Task Reintentar_el_mismo_pedido_no_lo_duplica_ni_avisa_otra_vez()
    {
        var pedido = Pedido();
        repositorio.GetByClientRequestIdAsync(negocio.Id, pedido.ClientRequestId, Arg.Any<CancellationToken>())
            .Returns(Datos.PedidoDeInvitado((taco, 2)));

        await servicio.CreateAsync(Codigo, pedido, CancellationToken.None);

        await repositorio.DidNotReceive().CreateAsync(Arg.Any<Guid>(), Arg.Any<CreateGuestOrderCommand>(), Arg.Any<TransferAccount?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
        avisos.DidNotReceive().Publish(Arg.Any<PushNotification>());
    }

    [Test]
    public void El_mismo_identificador_con_otros_productos_se_rechaza()
    {
        var pedido = Pedido(cantidad: 3);
        repositorio.GetByClientRequestIdAsync(negocio.Id, pedido.ClientRequestId, Arg.Any<CancellationToken>())
            .Returns(Datos.PedidoDeInvitado((taco, 2)));

        Assert.ThrowsAsync<CatalogValidationException>(() => servicio.CreateAsync(Codigo, pedido, CancellationToken.None));
    }

    [TestCase("123")]
    [TestCase("644-ABC-4567")]
    public void Un_telefono_invalido_se_rechaza(string telefono)
    {
        Assert.ThrowsAsync<CatalogValidationException>(() =>
            servicio.CreateAsync(Codigo, Pedido(telefono: telefono), CancellationToken.None));
    }

    [Test]
    public void Una_ubicacion_con_latitud_sin_longitud_se_rechaza()
    {
        Assert.ThrowsAsync<CatalogValidationException>(() =>
            servicio.CreateAsync(Codigo, Pedido(direccion: Datos.Direccion(longitud: null)), CancellationToken.None));
    }

    [TestCase(0)]
    [TestCase(21)]
    public void Cada_cantidad_debe_estar_entre_1_y_20(int cantidad)
    {
        Assert.ThrowsAsync<CatalogValidationException>(() =>
            servicio.CreateAsync(Codigo, Pedido(cantidad: cantidad), CancellationToken.None));
    }

    [Test]
    public void Un_link_con_formato_incorrecto_no_consulta_la_base_de_datos()
    {
        Assert.ThrowsAsync<PosnexResourceNotFoundException>(() =>
            servicio.CreateAsync("corto", Pedido(), CancellationToken.None));
        repositorio.DidNotReceive().GetBusinessByCodeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public void Otro_usuario_no_puede_ver_los_pedidos_de_un_negocio_ajeno()
    {
        repositorio.GetOwnedBusinessAsync(negocio.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Business?)null);

        Assert.ThrowsAsync<PosnexResourceNotFoundException>(() =>
            servicio.ListAsync(negocio.Id, Guid.NewGuid(), CancellationToken.None));
    }

    [Test]
    public async Task El_link_nuevo_tiene_12_caracteres_sin_letras_confusas()
    {
        var dueno = Guid.NewGuid();
        repositorio.GetOwnedBusinessAsync(negocio.Id, dueno, Arg.Any<CancellationToken>()).Returns(negocio);

        var codigo = await servicio.CreateLinkCodeAsync(negocio.Id, dueno, CancellationToken.None);

        Assert.That(codigo, Does.Match("^[a-hjkmnp-z2-9]{12}$"));
        Assert.That(negocio.OrderLinkCode, Is.EqualTo(codigo));
    }
}
