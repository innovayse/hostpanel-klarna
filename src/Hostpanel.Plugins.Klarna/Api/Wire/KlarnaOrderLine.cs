using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Api.Wire;

/// <summary>One order line of a Klarna Payments session (schema <c>order_line</c>).</summary>
public sealed class KlarnaOrderLine
{
    /// <summary>Gets the line type; this plugin always sends <c>digital</c>.</summary>
    [JsonPropertyName("type")]
    public required string Type { get; init; }

    /// <summary>Gets the merchant reference of the line, at most 255 characters.</summary>
    [JsonPropertyName("reference")]
    public required string Reference { get; init; }

    /// <summary>Gets the line name shown to the payer, 1 to 255 characters.</summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>Gets the quantity, a whole number.</summary>
    [JsonPropertyName("quantity")]
    public required long Quantity { get; init; }

    /// <summary>Gets the unit price in minor units, tax included.</summary>
    [JsonPropertyName("unit_price")]
    public required long UnitPrice { get; init; }

    /// <summary>Gets the tax rate with two implicit decimals (2000 is 20 %).</summary>
    [JsonPropertyName("tax_rate")]
    public required long TaxRate { get; init; }

    /// <summary>Gets the line total in minor units, tax included.</summary>
    [JsonPropertyName("total_amount")]
    public required long TotalAmount { get; init; }

    /// <summary>Gets the tax part of the line total in minor units.</summary>
    [JsonPropertyName("total_tax_amount")]
    public required long TotalTaxAmount { get; init; }
}
