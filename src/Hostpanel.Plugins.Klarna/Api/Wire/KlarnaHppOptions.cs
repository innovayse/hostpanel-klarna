using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Api.Wire;

/// <summary>The options of a Hosted Payment Page session (schema <c>OptionsV1</c>); only the place order mode is sent.</summary>
public sealed class KlarnaHppOptions
{
    /// <summary>Gets <c>CAPTURE_ORDER</c>: the page places and captures the order itself.</summary>
    [JsonPropertyName("place_order_mode")]
    public required string PlaceOrderMode { get; init; }
}
