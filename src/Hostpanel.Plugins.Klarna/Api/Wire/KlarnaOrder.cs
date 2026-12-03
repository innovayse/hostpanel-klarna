using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Api.Wire;

/// <summary>An order as <c>GET /ordermanagement/v1/orders/{id}</c> answers it (schema <c>Order</c>); only what the checks read.</summary>
public sealed class KlarnaOrder
{
    /// <summary>Gets the Klarna order id.</summary>
    [JsonPropertyName("order_id")]
    public string? OrderId { get; init; }

    /// <summary>Gets the order status, for example <c>CAPTURED</c>.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>Gets the fraud status: <c>ACCEPTED</c>, <c>PENDING</c> or <c>REJECTED</c>.</summary>
    [JsonPropertyName("fraud_status")]
    public string? FraudStatus { get; init; }

    /// <summary>Gets the order total in minor units.</summary>
    [JsonPropertyName("order_amount")]
    public long OrderAmount { get; init; }

    /// <summary>Gets the total of every capture in minor units.</summary>
    [JsonPropertyName("captured_amount")]
    public long CapturedAmount { get; init; }

    /// <summary>Gets the total of every refund in minor units.</summary>
    [JsonPropertyName("refunded_amount")]
    public long RefundedAmount { get; init; }

    /// <summary>Gets the ISO 4217 currency, in any case.</summary>
    [JsonPropertyName("purchase_currency")]
    public string? PurchaseCurrency { get; init; }

    /// <summary>Gets the merchant's order number the session was created with.</summary>
    [JsonPropertyName("merchant_reference1")]
    public string? MerchantReference1 { get; init; }

    /// <summary>Gets the refunds of the order.</summary>
    [JsonPropertyName("refunds")]
    public IReadOnlyList<KlarnaRefund>? Refunds { get; init; }
}
