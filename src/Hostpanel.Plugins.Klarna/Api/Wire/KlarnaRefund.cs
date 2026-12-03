using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Api.Wire;

/// <summary>One refund of an order (schema <c>Refund</c>).</summary>
public sealed class KlarnaRefund
{
    /// <summary>Gets the Klarna refund id.</summary>
    [JsonPropertyName("refund_id")]
    public string? RefundId { get; init; }

    /// <summary>Gets the refunded amount in minor units.</summary>
    [JsonPropertyName("refunded_amount")]
    public long RefundedAmount { get; init; }

    /// <summary>Gets the merchant reference the refund was sent with.</summary>
    [JsonPropertyName("reference")]
    public string? Reference { get; init; }
}
