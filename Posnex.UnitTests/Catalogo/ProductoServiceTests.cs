using NSubstitute;
using Posnex.BLL.Catalog;
using Posnex.Entities;

namespace Posnex.UnitTests.Catalogo;

[TestFixture]
public class ProductoServiceTests
{
    private readonly Guid negocio = Guid.NewGuid();
    private readonly Guid dueno = Guid.NewGuid();
    private readonly Guid categoria = Guid.NewGuid();
    private IProductRepository productos = null!;
    private IStockMovementRepository movimientos = null!;
    private ProductService servicio = null!;

    [SetUp]
    public void Preparar()
    {
        productos = Substitute.For<IProductRepository>();
        movimientos = Substitute.For<IStockMovementRepository>();
        productos.IsBusinessOwnerAsync(negocio, dueno, Arg.Any<CancellationToken>()).Returns(true);
        productos.CategoryExistsAsync(negocio, categoria, Arg.Any<CancellationToken>()).Returns(true);
        servicio = new ProductService(productos, movimientos);
    }

    private CreateProductCommand Nuevo(string sku = "COCA-600", string? imagen = null, decimal precio = 18m, int existencias = 0, Guid? id = null) =>
        new(new ProductCommand(categoria, " Coca-Cola 600 ml ", "Coca-Cola", sku, "7501055300075", 12m, precio, 5, imagen), existencias, id);

    [Test]
    public async Task Un_producto_nuevo_se_guarda_con_el_nombre_limpio()
    {
        var creado = await servicio.CreateAsync(negocio, dueno, Nuevo(), CancellationToken.None);

        Assert.That(creado.Name, Is.EqualTo("Coca-Cola 600 ml"));
        await productos.Received(1).AddAsync(Arg.Any<Product>(), Arg.Any<CancellationToken>());
        await movimientos.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Test]
    public async Task La_existencia_inicial_queda_registrada_como_movimiento()
    {
        await servicio.CreateAsync(negocio, dueno, Nuevo(existencias: 24), CancellationToken.None);

        await movimientos.Received(1).AddAsync(Arg.Is<StockMovement>(movimiento =>
            movimiento.Type == StockMovementType.Initial && movimiento.QuantityDelta == 24 && movimiento.StockAfter == 24),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public void Un_SKU_repetido_en_el_negocio_se_rechaza()
    {
        productos.SkuExistsAsync(negocio, "COCA-600", null, Arg.Any<CancellationToken>()).Returns(true);

        Assert.ThrowsAsync<CatalogValidationException>(() => servicio.CreateAsync(negocio, dueno, Nuevo(), CancellationToken.None));
        productos.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [TestCase("http://imagenes.example/coca.png")]
    [TestCase("javascript:alert(1)")]
    public void La_imagen_solo_acepta_direcciones_https(string imagen)
    {
        Assert.ThrowsAsync<CatalogValidationException>(() =>
            servicio.CreateAsync(negocio, dueno, Nuevo(imagen: imagen), CancellationToken.None));
    }

    [Test]
    public void El_precio_debe_ser_mayor_que_cero()
    {
        Assert.ThrowsAsync<CatalogValidationException>(() =>
            servicio.CreateAsync(negocio, dueno, Nuevo(precio: 0m), CancellationToken.None));
    }

    [Test]
    public async Task Reintentar_con_el_mismo_identificador_devuelve_el_producto_existente()
    {
        var id = Guid.NewGuid();
        var existente = Datos.Producto();
        productos.GetByClientRequestIdAsync(negocio, id, Arg.Any<CancellationToken>()).Returns(existente);

        var resultado = await servicio.CreateAsync(negocio, dueno, Nuevo(id: id), CancellationToken.None);

        Assert.That(resultado, Is.SameAs(existente));
        await productos.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Test]
    public void Un_usuario_ajeno_no_puede_crear_productos()
    {
        Assert.ThrowsAsync<PosnexResourceNotFoundException>(() =>
            servicio.CreateAsync(negocio, Guid.NewGuid(), Nuevo(), CancellationToken.None));
    }
}
