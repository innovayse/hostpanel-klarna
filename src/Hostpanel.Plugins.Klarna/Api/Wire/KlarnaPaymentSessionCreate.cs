using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Api.Wire;

/// <summary>The body of <c>POST /payments/v1/sessions</c> (schema <c>session_create</c>).</summary>
public sealed class KlarnaPaymentSessionCreate
{
    /// <summary>Gets the ISO 3166-1 alpha-2 purchase country.</summary>
    [JsonPropertyName("purchase_country")]
    public required string PurchaseCountry { get; init; }

    /// <summary>Gets the ISO 4217 three letter currency.</summary>
    [JsonPropertyName("purchase_currency")]
    public required string PurchaseCurrency { get; init; }

    /// <summary>Gets the RFC 1766 locale of the payment page, for example <c>en-SE</c>.</summary>
    [JsonPropertyName("locale")]
    public required string Locale { get; init; }

    /// <summary>Gets the order total in minor units, tax included.</summary>
    [JsonPropertyName("order_amount")]
    public required long OrderAmount { get; init; }

    /// <summary>Gets the tax part of the order total in minor units.</summary>
    [JsonPropertyName("order_tax_amount")]
    public required long OrderTaxAmount { get; init; }

    /// <summary>Gets the order lines; their totals add up to the order amount.</summary>
    [JsonPropertyName("order_lines")]
    public required IReadOnlyList<KlarnaOrderLine> OrderLines { get; init; }

    /// <summary>Gets the merchant's order number: the invoice payment number.</summary>
    [JsonPropertyName("merchant_reference1")]
    public required string MerchantReference1 { get; init; }

    /// <summary>Gets the session intent; this plugin always sends <c>buy</c>.</summary>
    [JsonPropertyName("intent")]
    public required string Intent { get; init; }
}
