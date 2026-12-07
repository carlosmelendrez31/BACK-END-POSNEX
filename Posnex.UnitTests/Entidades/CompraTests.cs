using Posnex.Entities;

namespace Posnex.UnitTests.Entidades;

[TestFixture]
public class CompraTests
{
    [Test]
    public void El_total_de_la_compra_suma_cantidad_por_costo()
    {
        var compra = new Purchase(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "COM-1", "Coca-Cola FEMSA", null, Datos.Ahora);

        compra.AddItem(Datos.Producto(), 12, 15.50m);
        compra.AddItem(Datos.Producto(), 3, 40m);

        Assert.Multiple(() =>
        {
            Assert.That(compra.Total, Is.EqualTo(306m));
            Assert.That(compra.Items, Has.Count.EqualTo(2));
            Assert.That(compra.Status, Is.EqualTo(PurchaseStatus.Received));
        });
    }

    [Test]
    public void Solo_marca_existencias_aplicadas_si_el_producto_las_controla()
    {
        var compra = new Purchase(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "COM-2", "Proveedor", null, Datos.Ahora);

        compra.AddItem(Datos.Producto(controlaExistencias: false), 1, 10m);

        Assert.That(compra.Items[0].StockApplied, Is.False);
    }

    [Test]
    public void Cancelar_cambia_el_estado_sin_borrar_la_compra()
    {
        var compra = new Purchase(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "COM-3", "Proveedor", null, Datos.Ahora);
        compra.AddItem(Datos.Producto(), 1, 10m);

        compra.Cancel(Datos.Ahora);

        Assert.Multiple(() =>
        {
            Assert.That(compra.Status, Is.EqualTo(PurchaseStatus.Cancelled));
            Assert.That(compra.Items, Is.Not.Empty);
        });
    }
}
