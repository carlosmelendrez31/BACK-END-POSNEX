using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Posnex.BLL.Businesses;
using Posnex.BLL.Common;
using Posnex.BLL.Restaurant;
using Posnex.Entities;

namespace Posnex.UnitTests.Restaurante;

/// <summary>El dueño da de alta meseros con usuario y contraseña; el mesero solo maneja sus comandas.</summary>
[TestFixture]
public class MeserosTests
{
    private readonly Guid negocio = Guid.NewGuid();
    private readonly Guid dueno = Guid.NewGuid();
    private IRestaurantRepository repositorio = null!;
    private IWaiterAccountService cuentas = null!;
    private RestaurantService servicio = null!;

    [SetUp]
    public void Preparar()
    {
        repositorio = Substitute.For<IRestaurantRepository>();
        cuentas = Substitute.For<IWaiterAccountService>();
        servicio = new RestaurantService(repositorio, cuentas);
    }

    [TestCase(" Luis.P ", "luis.p")]
    [TestCase("mesero_1", "mesero_1")]
    [TestCase("", null)]
    public void Normaliza_el_usuario(string usuario, string? esperado) =>
        Assert.That(WaiterAccounts.NormalizeUsername(usuario), Is.EqualTo(esperado));

    [TestCase("ab")]
    [TestCase("luis@correo.com")]
    [TestCase("con espacio")]
    public void Rechaza_usuarios_raros(string usuario) =>
        Assert.Throws<BusinessValidationException>(() => WaiterAccounts.NormalizeUsername(usuario));

    [Test]
    public async Task Crea_la_cuenta_y_la_liga_al_mesero()
    {
        var cuenta = Guid.NewGuid();
        cuentas.CreateAsync("luis", "Mesa#2026a", Arg.Any<CancellationToken>()).Returns(cuenta);

        await servicio.CreateWaiterAsync(negocio, dueno, new CreateWaiterCommand(" Luis ", null, "LUIS", "Mesa#2026a"),
            CancellationToken.None);

        await repositorio.Received(1).EnsureManagerAccessAsync(negocio, dueno, Arg.Any<CancellationToken>());
        await repositorio.Received(1).CreateWaiterAsync(negocio, dueno,
            Arg.Is<CreateWaiterCommand>(c => c.Name == "Luis" && c.Username == "luis" && c.Password == null),
            cuenta, Arg.Any<CancellationToken>());
    }

    [Test]
    public void Sin_acceso_al_negocio_no_crea_ninguna_cuenta()
    {
        repositorio.EnsureManagerAccessAsync(negocio, dueno, Arg.Any<CancellationToken>())
            .ThrowsAsync(new BusinessValidationException("No tienes acceso a este negocio."));

        Assert.ThrowsAsync<BusinessValidationException>(() => servicio.CreateWaiterAsync(negocio, dueno,
            new CreateWaiterCommand("Luis", null, "luis", "Mesa#2026a"), CancellationToken.None));
        cuentas.DidNotReceiveWithAnyArgs().CreateAsync(default!, default!, default);
    }

    [Test]
    public async Task Si_no_se_guarda_el_mesero_borra_la_cuenta()
    {
        var cuenta = Guid.NewGuid();
        cuentas.CreateAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(cuenta);
        repositorio.CreateWaiterAsync(negocio, dueno, Arg.Any<CreateWaiterCommand>(), cuenta, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("falló la base"));

        Assert.ThrowsAsync<InvalidOperationException>(() => servicio.CreateWaiterAsync(negocio, dueno,
            new CreateWaiterCommand("Luis", null, "luis", "Mesa#2026a"), CancellationToken.None));
        await cuentas.Received(1).DeleteAsync(cuenta, Arg.Any<CancellationToken>());
    }

    [Test]
    public void Usuario_sin_contrasena_no_se_acepta()
    {
        Assert.ThrowsAsync<BusinessValidationException>(() => servicio.CreateWaiterAsync(negocio, dueno,
            new CreateWaiterCommand("Luis", null, "luis", null), CancellationToken.None));
    }

    [Test]
    public async Task Desactivar_bloquea_la_cuenta()
    {
        var mesero = new RestaurantWaiter(negocio, "Luis", null, DateTimeOffset.UtcNow);
        var cuenta = Guid.NewGuid();
        mesero.LinkAccount(cuenta, "luis", DateTimeOffset.UtcNow);
        repositorio.FindWaiterAsync(negocio, mesero.Id, Arg.Any<CancellationToken>()).Returns(mesero);

        await servicio.UpdateWaiterAsync(negocio, dueno, mesero.Id,
            new UpdateWaiterCommand("Luis", null, false), CancellationToken.None);

        await cuentas.Received(1).SetActiveAsync(cuenta, false, Arg.Any<CancellationToken>());
        await cuentas.DidNotReceiveWithAnyArgs().SetPasswordAsync(default, default!, default);
    }

    [Test]
    public async Task La_comanda_del_mesero_queda_a_su_nombre_y_sin_descuento()
    {
        var usuario = Guid.NewGuid();
        var sesion = new WaiterSession(Guid.NewGuid(), negocio, "Luis", "Tacos Don Beto", "luis");
        repositorio.GetWaiterSessionAsync(usuario, Arg.Any<CancellationToken>()).Returns(sesion);
        var meseros = new WaiterService(repositorio);
        var platillo = Guid.NewGuid();

        await meseros.CreateOrderAsync(usuario,
            new UpdateRestaurantOrderCommand(" Mesa 3 ", " ", [new CreateRestaurantOrderItemCommand(platillo, 2)]),
            Guid.NewGuid(), CancellationToken.None);

        await repositorio.Received(1).CreateOrderAsync(negocio, usuario,
            Arg.Is<CreateRestaurantOrderCommand>(c => c.WaiterId == sesion.WaiterId && c.Discount == 0m
                && c.TableName == "Mesa 3" && c.KitchenNote == null),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public void Una_cuenta_que_no_es_de_mesero_no_entra()
    {
        var meseros = new WaiterService(repositorio);
        Assert.ThrowsAsync<BusinessAccessDeniedException>(() => meseros.GetSessionAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Test]
    public async Task El_mesero_solo_cambia_sus_comandas()
    {
        var usuario = Guid.NewGuid();
        var sesion = new WaiterSession(Guid.NewGuid(), negocio, "Luis", "Tacos Don Beto", "luis");
        repositorio.GetWaiterSessionAsync(usuario, Arg.Any<CancellationToken>()).Returns(sesion);
        var meseros = new WaiterService(repositorio);
        var comanda = Guid.NewGuid();

        await meseros.MarkServedAsync(usuario, comanda, CancellationToken.None);

        await repositorio.Received(1).ChangeOrderStatusAsync(negocio, usuario, comanda, "delivered", sesion.WaiterId,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public void Recalcula_el_total_al_editar_la_comanda()
    {
        var pedido = new Order(negocio, Guid.NewGuid(), dueno, "restaurant", 56m, null, null, "offline",
            DateTimeOffset.UtcNow, subtotal: 56m, discount: 0m, folio: "R-1", tableName: "Mesa 1",
            waiterId: Guid.NewGuid(), waiterName: "Luis");
        var linea = new OrderItem(pedido.Id, Guid.NewGuid(), "Taco", 2, 28m);
        pedido.Items.Add(linea);

        linea.ChangeQuantity(3);
        pedido.RecalculateRestaurantTotals(DateTimeOffset.UtcNow);

        Assert.That(pedido.Total, Is.EqualTo(84m));
    }
}
