using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Api.Wire;

/// <summary>The answer of <c>POST /payments/v1/sessions</c> (schema <c>merchant_session</c>); only the id is read.</summary>
public sealed class KlarnaPaymentSessionCreated
{
    /// <summary>Gets the Klarna Payments session id.</summary>
    [JsonPropertyName("session_id")]
    public string? SessionId { get; init; }
}
