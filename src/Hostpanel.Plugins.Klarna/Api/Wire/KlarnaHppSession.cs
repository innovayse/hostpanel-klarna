using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Api.Wire;

/// <summary>A Hosted Payment Page session as <c>GET /hpp/v1/sessions/{id}</c> and the status callback describe it (schema <c>SessionResponseV1</c>).</summary>
public sealed class KlarnaHppSession
{
    /// <summary>Gets the Hosted Payment Page session id.</summary>
    [JsonPropertyName("session_id")]
    public string? SessionId { get; init; }

    /// <summary>Gets the session status, for example <c>COMPLETED</c>.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>Gets the Klarna order id, set once the page placed the order.</summary>
    [JsonPropertyName("order_id")]
    public string? OrderId { get; init; }
}
