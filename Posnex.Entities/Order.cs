

namespace Posnex.Entities;

public sealed class Order
{
    private Order() { }

    public Guid Id { get; private set; }
    public Guid BusinessId { get; private set; }
    public Guid ClientRequestId { get; private set; }
    /// <summary>Usuario que lo capturó. Es nulo en los pedidos de clientes invitados.</summary>
    public Guid? CreatedBy { get; private set; }

    public string Folio { get; private set; } = string.Empty;

    public string Kind { get; private set; } = "sale";
    public string Status { get; private set; } = "confirmed";

    public decimal Subtotal { get; private set; }
    public decimal Discount { get; private set; }
    public decimal Total { get; private set; }

    public string? CustomerName { get; private set; }
    public string? CustomerPhone { get; private set; }

    public string? TableName { get; private set; }
    public Guid? WaiterId { get; private set; }
    public string? WaiterName { get; private set; }
    public string? KitchenNote { get; private set; }

    /// <summary>Dirección de entrega. Solo la tienen los pedidos a domicilio.</summary>
    public DeliveryAddress? DropoffAddress { get; private set; }

    /// <summary>Llave con la que el invitado consulta su pedido sin tener cuenta.</summary>
    public Guid? GuestToken { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }

    /// <summary>Envío a domicilio (<c>delivery</c>) o pasar a recoger (<c>pickup</c>).</summary>
    public string Fulfillment { get; private set; } = Entities.Fulfillment.Delivery;
    /// <summary>Dónde recoge el cliente; se copia del negocio al pedir.</summary>
    public string? PickupAddress { get; private set; }

    /// <summary>Cómo paga el cliente un pedido en línea: <c>cash</c> o <c>transfer</c>.</summary>
    public string PaymentMethod { get; private set; } = OnlinePayment.Cash;
    public string PaymentStatus { get; private set; } = OnlinePayment.OnDelivery;
    /// <summary>Cuenta que vio el cliente al pedir; no cambia aunque el negocio la cambie después.</summary>
    public TransferAccount? TransferAccount { get; private set; }
    public string? PaymentRejectionReason { get; private set; }
    public DateTimeOffset? PaymentReviewedAt { get; private set; }

    /// <summary>Texto corto para el concepto de la transferencia.</summary>
    public string PaymentReference => Folio.Length > 6 ? Folio[^6..].ToUpperInvariant() : Folio.ToUpperInvariant();

    public string Origin { get; private set; } = "offline";
    public bool HasConflict { get; private set; }

    public DateTimeOffset CapturedAt { get; private set; }
    public DateTimeOffset SyncedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public ICollection<OrderItem> Items { get; private set; } = new List<OrderItem>();
    public ICollection<OrderPayment> Payments { get; private set; } = new List<OrderPayment>();

    public Order(
        Guid businessId,
        Guid clientRequestId,
        Guid createdBy,
        string kind,
        decimal total,
        string? customerName,
        string? customerPhone,
        string origin,
        DateTimeOffset now,
        decimal? subtotal = null,
        decimal discount = 0m,
        string? folio = null,
        string? tableName = null,
        Guid? waiterId = null,
        string? waiterName = null,
        string? kitchenNote = null)
    {
        if (businessId == Guid.Empty)
            throw new ArgumentException("El negocio es obligatorio.");

        if (clientRequestId == Guid.Empty)
            throw new ArgumentException("El identificador de solicitud es obligatorio.");

        if (createdBy == Guid.Empty)
            throw new ArgumentException("El usuario es obligatorio.");

        if (kind is not ("sale" or "delivery" or "restaurant"))
            throw new ArgumentException("Tipo de pedido no válido.");

        if (origin is not ("online" or "offline"))
            throw new ArgumentException("Origen no válido.");

        var calculatedSubtotal = subtotal ?? total;

        if (calculatedSubtotal < 0)
            throw new ArgumentOutOfRangeException(nameof(subtotal));

        if (discount < 0 || discount > calculatedSubtotal)
            throw new ArgumentOutOfRangeException(
                nameof(discount),
                "El descuento debe estar entre cero y el subtotal.");

        if (total < 0 || total != calculatedSubtotal - discount)
            throw new ArgumentException(
                "El total debe ser igual al subtotal menos el descuento.");

        if (kind == "restaurant")
        {
            if (string.IsNullOrWhiteSpace(tableName))
                throw new ArgumentException("La mesa es obligatoria.");

            if (tableName.Trim().Length > 40)
                throw new ArgumentException("El nombre de la mesa no puede superar 40 caracteres.");

            if (waiterId is null || waiterId == Guid.Empty)
                throw new ArgumentException("El mesero es obligatorio.");

            if (string.IsNullOrWhiteSpace(waiterName))
                throw new ArgumentException("El nombre del mesero es obligatorio.");

            if (waiterName.Trim().Length > 120)
                throw new ArgumentException("El nombre del mesero no puede superar 120 caracteres.");
        }

        if (kitchenNote?.Length > 500)
            throw new ArgumentException("La nota de cocina no puede superar 500 caracteres.");

        if (folio?.Trim().Length > 40)
            throw new ArgumentException("El folio no puede superar 40 caracteres.");

        Id = Guid.NewGuid();
        BusinessId = businessId;
        ClientRequestId = clientRequestId;
        CreatedBy = createdBy;

        Folio = string.IsNullOrWhiteSpace(folio)
            ? $"TMP-{Id:N}"
            : folio.Trim();

        Kind = kind;
        Status = kind == "restaurant" ? "pending" : "confirmed";

        Subtotal = calculatedSubtotal;
        Discount = discount;
        Total = total;

        CustomerName = NormalizeOptionalText(customerName);
        CustomerPhone = NormalizeOptionalText(customerPhone);

        TableName = NormalizeOptionalText(tableName);
        WaiterId = waiterId;
        WaiterName = NormalizeOptionalText(waiterName);
        KitchenNote = NormalizeOptionalText(kitchenNote);

        Origin = origin;
        HasConflict = false;

        CapturedAt = now;
        SyncedAt = now;
        CreatedAt = now;
        UpdatedAt = now;
    }

    /// <summary>Pedido a domicilio que captura un cliente sin cuenta. Espera a que el negocio lo acepte.</summary>
    public static Order CreateGuest(
        Guid businessId, Guid clientRequestId, string folio, string customerName, string customerPhone,
        DeliveryAddress? address, string? note, DateTimeOffset now, TransferAccount? transferTo = null,
        string? pickupAddress = null) => new()
    {
        Fulfillment = pickupAddress is null ? Entities.Fulfillment.Delivery : Entities.Fulfillment.Pickup,
        PickupAddress = pickupAddress,
        PaymentMethod = transferTo is null ? OnlinePayment.Cash : OnlinePayment.Transfer,
        PaymentStatus = transferTo is null ? OnlinePayment.OnDelivery : OnlinePayment.AwaitingProof,
        TransferAccount = transferTo,
        Id = Guid.NewGuid(),
        BusinessId = businessId,
        ClientRequestId = clientRequestId,
        GuestToken = Guid.NewGuid(),
        Folio = folio,
        Kind = "delivery",
        Status = "pending",
        CustomerName = customerName,
        CustomerPhone = customerPhone,
        DropoffAddress = address,
        KitchenNote = note,
        Origin = "online",
        CapturedAt = now,
        SyncedAt = now,
        CreatedAt = now,
        UpdatedAt = now
    };

    public void AddGuestItem(Product product, int quantity)
    {
        var item = new OrderItem(Id, product.Id, product.Name, quantity, product.Price);
        Items.Add(item);
        Subtotal += item.LineTotal;
        Total = Subtotal;
    }

    public void Accept(DateTimeOffset now)
    {
        if (GuestToken is null || Status != "pending")
            throw new InvalidOperationException("Solo se puede aceptar un pedido pendiente.");
        Status = "confirmed";
        AcceptedAt = now;
        UpdatedAt = now;
    }

    /// <summary>El cliente subió (o volvió a subir) su comprobante.</summary>
    public void ReceivePaymentProof(DateTimeOffset now)
    {
        if (PaymentMethod != OnlinePayment.Transfer)
            throw new InvalidOperationException("Este pedido se paga en efectivo.");
        if (Status is "cancelled" or "completed")
            throw new InvalidOperationException("El pedido ya terminó.");
        if (PaymentStatus == OnlinePayment.Confirmed)
            throw new InvalidOperationException("El negocio ya confirmó tu pago.");
        PaymentStatus = OnlinePayment.InReview;
        PaymentRejectionReason = null;
        UpdatedAt = now;
    }

    /// <summary>El negocio vio el dinero en su cuenta. Queda registrado como pago del pedido.</summary>
    public OrderPayment ConfirmTransfer(DateTimeOffset now)
    {
        if (PaymentStatus != OnlinePayment.InReview)
            throw new InvalidOperationException("No hay un comprobante por revisar.");
        var payment = new OrderPayment(Id, OnlinePayment.Transfer, Total, PaymentReference, now);
        AddPayment(payment);
        PaymentStatus = OnlinePayment.Confirmed;
        PaymentReviewedAt = now;
        UpdatedAt = now;
        return payment;
    }

    public void RejectTransfer(string reason, DateTimeOffset now)
    {
        if (PaymentStatus != OnlinePayment.InReview)
            throw new InvalidOperationException("No hay un comprobante por revisar.");
        PaymentStatus = OnlinePayment.Rejected;
        PaymentRejectionReason = reason;
        PaymentReviewedAt = now;
        UpdatedAt = now;
    }

    public OrderPayment RecordOfflineCashPayment(decimal discount, decimal amount, DateTimeOffset now)
    {
        if (Kind != "sale" || Origin != "offline" || Status != "confirmed" || Payments.Count != 0)
            throw new InvalidOperationException("La venta no admite un nuevo cobro offline.");
        if (discount < 0 || amount <= 0 || Subtotal - discount != amount)
            throw new ArgumentException("El efectivo y el descuento no coinciden con la venta.");

        Discount = discount;
        Total = amount;
        var payment = new OrderPayment(Id, "cash", amount, null, CapturedAt);
        AddPayment(payment);
        ChangeStatus("completed", now);
        return payment;
    }

    public void AddPayment(OrderPayment payment)
    {
        ArgumentNullException.ThrowIfNull(payment);

        if (payment.OrderId != Id)
            throw new ArgumentException("El pago pertenece a otra venta.");

        if (Status is "cancelled" or "completed")
            throw new InvalidOperationException(
                "No se pueden agregar pagos a un pedido finalizado.");

        var currentPayments = Payments.Sum(x => x.Amount);

        if (currentPayments + payment.Amount > Total)
            throw new InvalidOperationException(
                "El importe de los pagos supera el total del pedido.");

        Payments.Add(payment);
    }

    public void ChangeStatus(string status, DateTimeOffset now)
    {
        var validStatus = Kind switch
        {
            "restaurant" => status is
                "pending" or
                "preparing" or
                "ready" or
                "delivered" or
                "completed" or
                "cancelled",

            _ => status is
                "confirmed" or
                "delivering" or
                "completed" or
                "cancelled"
        };

        if (!validStatus)
            throw new ArgumentException("Estado de pedido no válido.");

        if (Status is "cancelled" or "completed")
            throw new InvalidOperationException(
                "No se puede modificar un pedido finalizado.");

        Status = status;
        UpdatedAt = now;
    }

    public void UpdateRestaurantDetails(
        string tableName,
        Guid waiterId,
        string waiterName,
        string? kitchenNote,
        DateTimeOffset now)
    {
        if (Kind != "restaurant")
            throw new InvalidOperationException(
                "El pedido no es una comanda de restaurante.");

        if (Status is "cancelled" or "completed")
            throw new InvalidOperationException(
                "No se puede modificar una comanda finalizada.");

        if (string.IsNullOrWhiteSpace(tableName) || tableName.Trim().Length > 40)
            throw new ArgumentException("La mesa es obligatoria y no puede superar 40 caracteres.");

        if (waiterId == Guid.Empty)
            throw new ArgumentException("El mesero es obligatorio.");

        if (string.IsNullOrWhiteSpace(waiterName) || waiterName.Trim().Length > 120)
            throw new ArgumentException("El nombre del mesero es obligatorio y no puede superar 120 caracteres.");

        if (kitchenNote?.Length > 500)
            throw new ArgumentException("La nota de cocina no puede superar 500 caracteres.");

        TableName = tableName.Trim();
        WaiterId = waiterId;
        WaiterName = waiterName.Trim();
        KitchenNote = NormalizeOptionalText(kitchenNote);
        UpdatedAt = now;
    }

    /// <summary>Recalcula la comanda después de agregar o quitar platillos.</summary>
    public void RecalculateRestaurantTotals(DateTimeOffset now)
    {
        if (Kind != "restaurant")
            throw new InvalidOperationException("El pedido no es una comanda de restaurante.");
        var subtotal = Items.Sum(item => item.LineTotal);
        if (Discount > subtotal)
            throw new InvalidOperationException("El descuento supera el nuevo subtotal de la comanda.");
        Subtotal = subtotal;
        Total = subtotal - Discount;
        UpdatedAt = now;
    }

    public bool HasBeenPaid()
    {
        return Payments.Sum(payment => payment.Amount) == Total;
    }

    private static string? NormalizeOptionalText(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();
    }
}
