using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Api.Wire;

/// <summary>The body of <c>POST /ordermanagement/v1/orders/{id}/refunds</c> (schema <c>RefundObject</c>).</summary>
public sealed class KlarnaRefundCreate
{
    /// <summary>Gets the amount to refund in minor units.</summary>
    [JsonPropertyName("refunded_amount")]
    public required long RefundedAmount { get; init; }

    /// <summary>Gets the host's refund id, so a retried refund can be found on the order.</summary>
    [JsonPropertyName("reference")]
    public required string Reference { get; init; }
}
