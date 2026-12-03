using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Payments;

/// <summary>
/// What the plugin itself asked Klarna for when it created a payment. It is the reference every answer from Klarna is
/// compared against before a payment is reported paid, because Klarna's redirects and callbacks are not signed. It holds
/// no credential and no payer data: the callback token is kept only as its SHA-256 hash.
/// </summary>
internal sealed class KlarnaPaymentRecord
{
    /// <summary>Gets the host's order number, sent to Klarna as <c>merchant_reference1</c>.</summary>
    [JsonPropertyName("orderNumber")]
    public required string OrderNumber { get; init; }

    /// <summary>Gets the amount asked for, in minor units.</summary>
    [JsonPropertyName("amountMinor")]
    public required long AmountMinor { get; init; }

    /// <summary>Gets the ISO 4217 three letter currency asked for, upper case.</summary>
    [JsonPropertyName("currency")]
    public required string CurrencyAlpha { get; init; }

    /// <summary>Gets the Hosted Payment Page session id, the gateway order id the host keeps.</summary>
    [JsonPropertyName("hppSessionId")]
    public required string HppSessionId { get; init; }

    /// <summary>Gets the address the payer is sent to, returned again when the same order number is retried.</summary>
    [JsonPropertyName("redirectUrl")]
    public required string RedirectUrl { get; init; }

    /// <summary>
    /// Gets the lower case hex SHA-256 hash of the status callback token, or <see langword="null"/> when no callback
    /// address was registered.
    /// </summary>
    [JsonPropertyName("callbackTokenHash")]
    public string? CallbackTokenHash { get; init; }
}
