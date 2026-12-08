using NSubstitute;
using Posnex.BLL.Catalog;
using Posnex.BLL.CustomerOrders;
using Posnex.BLL.Notifications;
using Posnex.Entities;

namespace Posnex.UnitTests.Pedidos;

/// <summary>Pago por transferencia del pedido en línea: CLABE, comprobante y revisión del negocio.</summary>
[TestFixture]
public class PagoPorTransferenciaTests
{
    private const string Codigo = "abcdefghjkmn";
    // CLABE de prueba con dígito de control correcto.
    private const string Clabe = "002180700001234569";
    private readonly Guid dueno = Guid.NewGuid();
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
        repositorio.GetOwnedBusinessAsync(negocio.Id, dueno, Arg.Any<CancellationToken>()).Returns(negocio);
    }

    private CreateGuestOrderCommand Pedido(string formaDePago) =>
        new(Guid.NewGuid(), "Ana", "6441234567", Datos.Direccion(), null, [new GuestOrderItemCommand(taco.Id, 2)], formaDePago);

    private static Order PedidoPorTransferencia(Product? producto = null)
    {
        var pedido = Order.CreateGuest(Guid.NewGuid(), Guid.NewGuid(), "P-20261206-ABC123", "Ana", "6441234567",
            Datos.Direccion(), null, Datos.Ahora, new TransferAccount(Clabe, "Banamex", "Beto"));
        pedido.AddGuestItem(producto ?? Datos.Producto(precio: 50m), 2);
        return pedido;
    }

    [TestCase(Clabe, true)]
    [TestCase("002180700001234560", false)]
    [TestCase("00218070000123456", false)]
    [TestCase("00218070000123456A", false)]
    public void Revisa_el_digito_de_control_de_la_CLABE(string clabe, bool valida) =>
        Assert.That(TransferAccount.IsValidClabe(clabe), Is.EqualTo(valida));

    [Test]
    public async Task El_negocio_guarda_su_cuenta_sin_espacios()
    {
        await servicio.UpdatePaymentSettingsAsync(negocio.Id, dueno,
            new UpdatePaymentSettingsCommand(true, "002 180 70000123456 9", " Banamex ", "Beto Pérez"), CancellationToken.None);

        Assert.That(negocio.AcceptsTransfers, Is.True);
        Assert.That(negocio.TransferAccount, Is.EqualTo(new TransferAccount(Clabe, "Banamex", "Beto Pérez")));
        await repositorio.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [TestCase(true, "", "", "")]
    [TestCase(true, "002180700001234560", "Banamex", "Beto")]
    [TestCase(false, Clabe, "", "Beto")]
    public void Rechaza_una_cuenta_incompleta_o_con_CLABE_mala(bool acepta, string clabe, string banco, string titular)
    {
        Assert.ThrowsAsync<CatalogValidationException>(() => servicio.UpdatePaymentSettingsAsync(negocio.Id, dueno,
            new UpdatePaymentSettingsCommand(acepta, clabe, banco, titular), CancellationToken.None));
        Assert.That(negocio.AcceptsTransfers, Is.False);
    }

    [Test]
    public async Task El_pedido_por_transferencia_copia_la_cuenta_del_negocio()
    {
        negocio.UpdateTransferSettings(true, new TransferAccount(Clabe, "Banamex", "Beto"), Datos.Ahora);
        repositorio.CreateAsync(negocio.Id, Arg.Any<CreateGuestOrderCommand>(), Arg.Any<TransferAccount?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(PedidoPorTransferencia(taco));

        await servicio.CreateAsync(Codigo, Pedido(OnlinePayment.Transfer), CancellationToken.None);

        await repositorio.Received(1).CreateAsync(negocio.Id, Arg.Any<CreateGuestOrderCommand>(),
            negocio.TransferAccount, null, Arg.Any<CancellationToken>());
    }

    [Test]
    public void Si_el_negocio_apago_las_transferencias_no_deja_pedir_asi()
    {
        negocio.UpdateTransferSettings(false, new TransferAccount(Clabe, "Banamex", "Beto"), Datos.Ahora);

        Assert.ThrowsAsync<CatalogValidationException>(() =>
            servicio.CreateAsync(Codigo, Pedido(OnlinePayment.Transfer), CancellationToken.None));
    }

    [Test]
    public void Una_forma_de_pago_desconocida_se_rechaza() =>
        Assert.ThrowsAsync<CatalogValidationException>(() => servicio.CreateAsync(Codigo, Pedido("bitcoin"), CancellationToken.None));

    [Test]
    public void El_pedido_nuevo_espera_comprobante_y_da_una_referencia_corta()
    {
        var pedido = PedidoPorTransferencia();

        Assert.That((pedido.PaymentMethod, pedido.PaymentStatus, pedido.PaymentReference),
            Is.EqualTo((OnlinePayment.Transfer, OnlinePayment.AwaitingProof, "ABC123")));
    }

    [Test]
    public void Confirmar_registra_el_pago_por_el_total()
    {
        var pedido = PedidoPorTransferencia();
        pedido.ReceivePaymentProof(Datos.Ahora);

        var pago = pedido.ConfirmTransfer(Datos.Ahora);

        Assert.That((pago.Method, pago.Amount, pago.Reference), Is.EqualTo((OnlinePayment.Transfer, 100m, "ABC123")));
        Assert.That(pedido.PaymentStatus, Is.EqualTo(OnlinePayment.Confirmed));
        Assert.That(pedido.HasBeenPaid(), Is.True);
    }

    [Test]
    public void Rechazado_el_cliente_puede_subir_otro_y_se_borra_el_motivo()
    {
        var pedido = PedidoPorTransferencia();
        pedido.ReceivePaymentProof(Datos.Ahora);
        pedido.RejectTransfer("No llegó", Datos.Ahora);
        Assert.That((pedido.PaymentStatus, pedido.PaymentRejectionReason), Is.EqualTo((OnlinePayment.Rejected, "No llegó")));

        pedido.ReceivePaymentProof(Datos.Ahora);

        Assert.That((pedido.PaymentStatus, pedido.PaymentRejectionReason), Is.EqualTo((OnlinePayment.InReview, (string?)null)));
    }

    [Test]
    public void No_se_confirma_sin_comprobante_ni_se_cambia_ya_confirmado()
    {
        var pedido = PedidoPorTransferencia();
        Assert.Throws<InvalidOperationException>(() => pedido.ConfirmTransfer(Datos.Ahora));

        pedido.ReceivePaymentProof(Datos.Ahora);
        pedido.ConfirmTransfer(Datos.Ahora);
        Assert.Throws<InvalidOperationException>(() => pedido.ReceivePaymentProof(Datos.Ahora));
    }

    [Test]
    public void Un_pedido_en_efectivo_no_recibe_comprobante()
    {
        var pedido = Datos.PedidoDeInvitado((taco, 1));

        Assert.That(pedido.PaymentStatus, Is.EqualTo(OnlinePayment.OnDelivery));
        Assert.Throws<InvalidOperationException>(() => pedido.ReceivePaymentProof(Datos.Ahora));
    }

    [TestCase(new byte[] { 0x3C, 0x73, 0x63, 0x72, 0x69, 0x70, 0x74 })]
    [TestCase(new byte[0])]
    public void Rechaza_archivos_que_no_son_foto_ni_PDF(byte[] contenido)
    {
        Assert.ThrowsAsync<CatalogValidationException>(() =>
            servicio.UploadReceiptAsync(Guid.NewGuid(), contenido, CancellationToken.None));
        repositorio.DidNotReceiveWithAnyArgs().SaveReceiptAsync(default, default!, default!, default);
    }

    [Test]
    public async Task Un_PDF_se_guarda_como_PDF_y_avisa_al_negocio()
    {
        var pedido = PedidoPorTransferencia();
        repositorio.SaveReceiptAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns((pedido, "Tacos Don Beto"));

        await servicio.UploadReceiptAsync(Guid.NewGuid(), "%PDF-1.4 comprobante"u8.ToArray(), CancellationToken.None);

        await repositorio.Received(1).SaveReceiptAsync(Arg.Any<Guid>(), "application/pdf", Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
        avisos.Received(1).Publish(Arg.Is<PushNotification>(aviso => aviso.Title == "Comprobante de pago recibido"));
    }

    [Test]
    public void Rechazar_pide_un_motivo() =>
        Assert.ThrowsAsync<CatalogValidationException>(() =>
            servicio.RejectTransferAsync(negocio.Id, Guid.NewGuid(), dueno, "  ", CancellationToken.None));
}
