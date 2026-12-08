using NSubstitute;
using Posnex.BLL.Businesses;
using Posnex.BLL.Restaurant;

namespace Posnex.UnitTests.Restaurante;

/// <summary>El restaurante decide si el mesero cobra en la mesa (efectivo o transferencia) o todo se cobra en caja.</summary>
[TestFixture]
public class CobroDelMeseroTests
{
    private readonly Guid negocio = Guid.NewGuid();
    private readonly Guid usuario = Guid.NewGuid();
    private readonly Guid comanda = Guid.NewGuid();
    private IRestaurantRepository repositorio = null!;
    private WaiterService meseros = null!;

    [SetUp]
    public void Preparar()
    {
        repositorio = Substitute.For<IRestaurantRepository>();
        meseros = new WaiterService(repositorio);
    }

    private WaiterSession Sesion(bool puedeCobrar)
    {
        var sesion = new WaiterSession(Guid.NewGuid(), negocio, "Luis", "Tacos Don Beto", "luis", puedeCobrar);
        repositorio.GetWaiterSessionAsync(usuario, Arg.Any<CancellationToken>()).Returns(sesion);
        return sesion;
    }

    [TestCase("cash")]
    [TestCase("transfer")]
    public async Task Cobra_la_comanda_a_nombre_del_mesero(string metodo)
    {
        var sesion = Sesion(puedeCobrar: true);

        await meseros.CheckoutAsync(usuario, comanda, new WaiterCheckoutCommand(metodo, "  "), CancellationToken.None);

        await repositorio.Received(1).CheckoutAsync(negocio, usuario, comanda,
            Arg.Is<CheckoutRestaurantOrderCommand>(c =>
                c.Payments.Count == 1 && c.Payments[0].Method == metodo && c.Payments[0].Reference == null),
            sesion.WaiterId, Arg.Any<CancellationToken>());
    }

    [Test]
    public void Si_se_cobra_en_caja_el_mesero_no_puede_cobrar()
    {
        Sesion(puedeCobrar: false);

        var error = Assert.ThrowsAsync<BusinessValidationException>(() =>
            meseros.CheckoutAsync(usuario, comanda, new WaiterCheckoutCommand("cash", null), CancellationToken.None));

        Assert.That(error!.Message, Does.Contain("caja"));
        repositorio.DidNotReceiveWithAnyArgs().CheckoutAsync(default, default, default, default!, default, default);
    }

    [TestCase("card")]
    [TestCase("bitcoin")]
    public void El_mesero_solo_cobra_efectivo_o_transferencia(string metodo)
    {
        Sesion(puedeCobrar: true);

        Assert.ThrowsAsync<BusinessValidationException>(() =>
            meseros.CheckoutAsync(usuario, comanda, new WaiterCheckoutCommand(metodo, null), CancellationToken.None));
    }

    [Test]
    public async Task El_cobro_en_caja_no_queda_a_nombre_de_un_mesero()
    {
        var servicio = new RestaurantService(repositorio, Substitute.For<IWaiterAccountService>());
        var pago = new CheckoutRestaurantOrderCommand([new CreateRestaurantPaymentCommand("card", 120m, null)]);

        await servicio.CheckoutAsync(negocio, usuario, comanda, pago, CancellationToken.None);

        await repositorio.Received(1).CheckoutAsync(negocio, usuario, comanda, pago, null, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task El_dueno_elige_quien_cobra()
    {
        var servicio = new RestaurantService(repositorio, Substitute.For<IWaiterAccountService>());

        await servicio.UpdateSettingsAsync(negocio, usuario, new RestaurantSettings(true), CancellationToken.None);

        await repositorio.Received(1).UpdateSettingsAsync(negocio, usuario,
            Arg.Is<RestaurantSettings>(s => s.WaitersCanCharge), Arg.Any<CancellationToken>());
    }
}
