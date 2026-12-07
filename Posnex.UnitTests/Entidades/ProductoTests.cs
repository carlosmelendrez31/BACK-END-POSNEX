using Posnex.Entities;

namespace Posnex.UnitTests.Entidades;

[TestFixture]
public class ProductoTests
{
    [Test]
    public void Una_entrada_suma_existencias_y_devuelve_las_anteriores()
    {
        var producto = Datos.Producto(existencias: 10);

        var anteriores = producto.ApplyStockDelta(5, Datos.Ahora);

        Assert.Multiple(() =>
        {
            Assert.That(anteriores, Is.EqualTo(10));
            Assert.That(producto.Stock, Is.EqualTo(15));
        });
    }

    [Test]
    public void No_permite_sacar_mas_de_lo_que_hay()
    {
        var producto = Datos.Producto(existencias: 3);

        Assert.Throws<InvalidOperationException>(() => producto.ApplyStockDelta(-4, Datos.Ahora));
        Assert.That(producto.Stock, Is.EqualTo(3), "Las existencias no deben cambiar si la salida falla.");
    }

    [TestCase(0)]
    [TestCase(-2)]
    public void Vender_una_cantidad_que_no_es_positiva_es_un_error(int cantidad)
    {
        var producto = Datos.Producto();

        Assert.Throws<ArgumentOutOfRangeException>(() => producto.DecreaseStock(cantidad, Datos.Ahora));
    }

    [Test]
    public void Un_producto_sin_control_de_existencias_no_las_descuenta()
    {
        var producto = Datos.Producto(existencias: 0, controlaExistencias: false);

        producto.DecreaseStock(5, Datos.Ahora);

        Assert.That(producto.Stock, Is.Zero);
    }

    [Test]
    public void Borrar_un_producto_lo_oculta_y_lo_desactiva()
    {
        var producto = Datos.Producto();

        producto.SoftDelete(Datos.Ahora);

        Assert.Multiple(() =>
        {
            Assert.That(producto.IsDeleted, Is.True);
            Assert.That(producto.IsActive, Is.False);
        });
    }
}
