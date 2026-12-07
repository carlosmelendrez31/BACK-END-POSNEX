using NSubstitute;
using Posnex.BLL.Businesses;
using Posnex.BLL.Sales;
using Posnex.Entities;

namespace Posnex.UnitTests.Ventas;

[TestFixture]
public class VentaServiceTests
{
    private ISaleRepository repositorio = null!;
    private SaleService servicio = null!;

    [SetUp]
    public void Preparar()
    {
        repositorio = Substitute.For<ISaleRepository>();
        servicio = new SaleService(repositorio);
    }

    private static CreateSaleCommand Venta(
        IReadOnlyList<CreateSaleItemCommand>? productos = null, string metodo = "cash", decimal importe = 50m, decimal descuento = 0m) =>
        new(Guid.NewGuid(), descuento, "  Ana  ", "   ",
            productos ?? [new CreateSaleItemCommand(Guid.NewGuid(), 2)],
            [new CreateSalePaymentCommand(metodo, importe, null)]);

    [Test]
    public async Task Una_venta_valida_se_guarda_con_los_datos_limpios()
    {
        repositorio.CreateAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CreateSaleCommand>(), Arg.Any<CancellationToken>())
            .Returns(new Order(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "sale", 50m, null, null, "online", Datos.Ahora));
        await servicio.CreateAsync(Guid.NewGuid(), Guid.NewGuid(), Venta(metodo: "  CASH "), CancellationToken.None);

        await repositorio.Received(1).CreateAsync(Arg.Any<Guid>(), Arg.Any<Guid>(),
            Arg.Is<CreateSaleCommand>(venta => venta.CustomerName == "Ana" && venta.CustomerPhone == null
                && venta.Payments[0].Method == "cash"),
            Arg.Any<CancellationToken>());
    }

    private static IEnumerable<TestCaseData> VentasInvalidas()
    {
        var producto = Guid.NewGuid();
        yield return new TestCaseData(Venta(productos: [])).SetName("Una venta sin productos se rechaza");
        yield return new TestCaseData(Venta(productos: [new(producto, 1), new(producto, 2)])).SetName("Un producto repetido se rechaza");
        yield return new TestCaseData(Venta(productos: [new(Guid.NewGuid(), 0)])).SetName("Una cantidad en cero se rechaza");
        yield return new TestCaseData(Venta(metodo: "bitcoin")).SetName("Un metodo de pago desconocido se rechaza");
        yield return new TestCaseData(Venta(importe: 10.555m)).SetName("Un importe con tres decimales se rechaza");
        yield return new TestCaseData(Venta(descuento: -1m)).SetName("Un descuento negativo se rechaza");
    }

    [TestCaseSource(nameof(VentasInvalidas))]
    public void Las_ventas_invalidas_no_llegan_a_la_base_de_datos(CreateSaleCommand venta)
    {
        Assert.ThrowsAsync<BusinessValidationException>(() =>
            servicio.CreateAsync(Guid.NewGuid(), Guid.NewGuid(), venta, CancellationToken.None));
        repositorio.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default);
    }

    [Test]
    public void Sin_usuario_no_se_pueden_listar_ventas()
    {
        Assert.ThrowsAsync<BusinessValidationException>(() =>
            servicio.ListAsync(Guid.NewGuid(), Guid.Empty, CancellationToken.None));
    }
}
