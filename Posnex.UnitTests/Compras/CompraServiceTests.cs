using NSubstitute;
using Posnex.BLL.Catalog;
using Posnex.BLL.Purchases;
using Posnex.Entities;

namespace Posnex.UnitTests.Compras;

[TestFixture]
public class CompraServiceTests
{
    private readonly Guid negocio = Guid.NewGuid();
    private readonly Guid dueno = Guid.NewGuid();
    private IPurchaseRepository repositorio = null!;
    private PurchaseService servicio = null!;
    private Product refresco = null!;

    [SetUp]
    public void Preparar()
    {
        repositorio = Substitute.For<IPurchaseRepository>();
        repositorio.IsBusinessOwnerAsync(negocio, dueno, Arg.Any<CancellationToken>()).Returns(true);
        servicio = new PurchaseService(repositorio);
        refresco = Datos.Producto();
    }

    private CreatePurchaseCommand Compra(string proveedor = " Coca-Cola FEMSA ", int cantidad = 12, decimal costo = 15.50m, Guid? id = null) =>
        new(id ?? Guid.NewGuid(), proveedor, null, [new PurchaseItemCommand(refresco.Id, cantidad, costo)]);

    private Purchase CompraGuardada(int cantidad = 12, decimal costo = 15.50m)
    {
        var compra = new Purchase(negocio, Guid.NewGuid(), dueno, "COM-1", "Coca-Cola FEMSA", null, Datos.Ahora);
        compra.AddItem(refresco, cantidad, costo);
        return compra;
    }

    [Test]
    public async Task Una_compra_valida_se_guarda_con_el_proveedor_sin_espacios()
    {
        repositorio.CreateAsync(negocio, dueno, Arg.Any<CreatePurchaseCommand>(), Arg.Any<CancellationToken>()).Returns(CompraGuardada());

        await servicio.CreateAsync(negocio, dueno, Compra(), CancellationToken.None);

        await repositorio.Received(1).CreateAsync(negocio, dueno,
            Arg.Is<CreatePurchaseCommand>(compra => compra.SupplierName == "Coca-Cola FEMSA"), Arg.Any<CancellationToken>());
    }

    [Test]
    public void Quien_no_es_dueno_no_puede_registrar_compras()
    {
        Assert.ThrowsAsync<PosnexResourceNotFoundException>(() =>
            servicio.CreateAsync(negocio, Guid.NewGuid(), Compra(), CancellationToken.None));
        repositorio.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default);
    }

    [TestCase("   ")]
    [TestCase("")]
    public void El_proveedor_es_obligatorio(string proveedor)
    {
        Assert.ThrowsAsync<CatalogValidationException>(() =>
            servicio.CreateAsync(negocio, dueno, Compra(proveedor: proveedor), CancellationToken.None));
    }

    [Test]
    public void Un_costo_negativo_se_rechaza()
    {
        Assert.ThrowsAsync<CatalogValidationException>(() =>
            servicio.CreateAsync(negocio, dueno, Compra(costo: -1m), CancellationToken.None));
    }

    [Test]
    public async Task Reintentar_la_misma_compra_devuelve_la_original()
    {
        var compra = Compra();
        var guardada = CompraGuardada();
        repositorio.GetByClientRequestIdAsync(negocio, compra.ClientRequestId, Arg.Any<CancellationToken>()).Returns(guardada);

        var resultado = await servicio.CreateAsync(negocio, dueno, compra, CancellationToken.None);

        Assert.That(resultado, Is.SameAs(guardada));
        await repositorio.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default);
    }

    [Test]
    public void El_mismo_identificador_con_otro_costo_se_rechaza()
    {
        var compra = Compra(costo: 20m);
        repositorio.GetByClientRequestIdAsync(negocio, compra.ClientRequestId, Arg.Any<CancellationToken>()).Returns(CompraGuardada());

        Assert.ThrowsAsync<CatalogValidationException>(() => servicio.CreateAsync(negocio, dueno, compra, CancellationToken.None));
    }
}
