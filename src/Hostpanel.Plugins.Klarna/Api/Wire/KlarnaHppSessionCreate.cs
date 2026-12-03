using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Api.Wire;

/// <summary>The body of <c>POST /hpp/v1/sessions</c> (schema <c>SessionCreationRequestV1</c>).</summary>
public sealed class KlarnaHppSessionCreate
{
    /// <summary>Gets the absolute address of the Klarna Payments session the page pays.</summary>
    [JsonPropertyName("payment_session_url")]
    public required string PaymentSessionUrl { get; init; }

    /// <summary>Gets where the payer and the callbacks go.</summary>
    [JsonPropertyName("merchant_urls")]
    public required KlarnaHppMerchantUrls MerchantUrls { get; init; }

    /// <summary>Gets the page options.</summary>
    [JsonPropertyName("options")]
    public required KlarnaHppOptions Options { get; init; }
}
