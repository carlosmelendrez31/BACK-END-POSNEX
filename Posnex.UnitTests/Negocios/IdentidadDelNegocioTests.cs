using NSubstitute;
using Posnex.BLL.Businesses;
using Posnex.Entities;

namespace Posnex.UnitTests.Negocios;

/// <summary>Colores y tema del negocio: se guardan al crear y al editar.</summary>
[TestFixture]
public class IdentidadDelNegocioTests
{
    private readonly Guid dueno = Guid.NewGuid();
    private IBusinessRepository negocios = null!;
    private BusinessService servicio = null!;

    [SetUp]
    public void Preparar()
    {
        negocios = Substitute.For<IBusinessRepository>();
        servicio = new BusinessService(negocios);
    }

    private static Business Existente() => new(Guid.NewGuid(), "Tienda", BusinessType.Ecommerce,
        "#304D3D", "#E6C98B", null, DateTimeOffset.UtcNow, "#3355FF", "dark");

    [Test]
    public async Task Al_crear_guarda_los_tres_colores_y_el_tema()
    {
        var negocio = await servicio.CreateAsync(new CreateBusinessCommand("Tienda", BusinessType.Ecommerce,
            "#AA3366", "#11CC88", null, "#3355FF", "dark"), dueno, CancellationToken.None);

        Assert.That((negocio.PrimaryColor, negocio.SecondaryColor, negocio.AccentColor, negocio.Theme),
            Is.EqualTo(("#AA3366", "#11CC88", "#3355FF", "dark")));
        await negocios.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Sin_acento_ni_tema_usa_los_de_siempre()
    {
        var negocio = await servicio.CreateAsync(new CreateBusinessCommand("Tienda", BusinessType.Ecommerce,
            "#AA3366", "#11CC88", null), dueno, CancellationToken.None);

        Assert.That((negocio.AccentColor, negocio.Theme), Is.EqualTo((Business.DefaultAccentColor, Business.DefaultTheme)));
    }

    [Test]
    public async Task Al_editar_cambia_los_colores_y_guarda()
    {
        var negocio = Existente();
        negocios.GetForUserAsync(negocio.Id, dueno, Arg.Any<CancellationToken>()).Returns(negocio);

        await servicio.UpdateAsync(negocio.Id, new UpdateBusinessCommand("Tienda", "#123456", "#ABCDEF", null,
            "#FF8800", "light"), dueno, CancellationToken.None);

        Assert.That((negocio.PrimaryColor, negocio.SecondaryColor, negocio.AccentColor, negocio.Theme),
            Is.EqualTo(("#123456", "#ABCDEF", "#FF8800", "light")));
        await negocios.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Un_cliente_anterior_que_no_manda_acento_no_lo_borra()
    {
        var negocio = Existente();
        negocios.GetForUserAsync(negocio.Id, dueno, Arg.Any<CancellationToken>()).Returns(negocio);

        await servicio.UpdateAsync(negocio.Id, new UpdateBusinessCommand("Tienda", "#123456", "#ABCDEF", null),
            dueno, CancellationToken.None);

        Assert.That((negocio.AccentColor, negocio.Theme), Is.EqualTo(("#3355FF", "dark")));
    }

    [TestCase("#12345", "light")]
    [TestCase("rojo", "light")]
    [TestCase("#123456", "azul")]
    public void Rechaza_colores_o_tema_invalidos(string acento, string tema)
    {
        Assert.ThrowsAsync<BusinessValidationException>(() => servicio.CreateAsync(new CreateBusinessCommand(
            "Tienda", BusinessType.Ecommerce, "#AA3366", "#11CC88", null, acento, tema), dueno, CancellationToken.None));
    }
}
