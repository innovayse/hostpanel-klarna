namespace Hostpanel.Plugins.Klarna.Payments;

/// <summary>The order and fraud status values of the Order Management API (<c>Order.status</c>, <c>Order.fraud_status</c>).</summary>
internal static class KlarnaOrderStatus
{
    /// <summary>The order is authorized and not captured.</summary>
    public const string Authorized = "AUTHORIZED";

    /// <summary>Part of the order is captured.</summary>
    public const string PartCaptured = "PART_CAPTURED";

    /// <summary>The whole order is captured.</summary>
    public const string Captured = "CAPTURED";

    /// <summary>The order was cancelled.</summary>
    public const string Cancelled = "CANCELLED";

    /// <summary>The authorization expired.</summary>
    public const string Expired = "EXPIRED";

    /// <summary>The order is closed.</summary>
    public const string Closed = "CLOSED";

    /// <summary>Klarna accepted the order after its fraud check.</summary>
    public const string FraudAccepted = "ACCEPTED";

    /// <summary>Klarna's fraud check has not finished.</summary>
    public const string FraudPending = "PENDING";

    /// <summary>Klarna rejected the order in its fraud check.</summary>
    public const string FraudRejected = "REJECTED";
}
