namespace Posnex.Entities;

/// <summary>Cómo y en qué punto va el pago de un pedido en línea.</summary>
/// <summary>Cómo recibe el cliente su pedido en línea.</summary>
public static class Fulfillment
{
    public const string Delivery = "delivery";
    public const string Pickup = "pickup";
}

public static class OnlinePayment
{
    public const string Cash = "cash";
    public const string Transfer = "transfer";

    /// <summary>Efectivo: se cobra al entregar.</summary>
    public const string OnDelivery = "on_delivery";
    /// <summary>Transferencia: falta que el cliente suba su comprobante.</summary>
    public const string AwaitingProof = "awaiting_proof";
    /// <summary>Transferencia: el negocio tiene que revisar el comprobante.</summary>
    public const string InReview = "in_review";
    public const string Confirmed = "confirmed";
    public const string Rejected = "rejected";
}
