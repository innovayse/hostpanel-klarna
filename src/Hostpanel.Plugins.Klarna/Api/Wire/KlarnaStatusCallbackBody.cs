using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Api.Wire;

/// <summary>The body Klarna posts to <c>merchant_urls.status_update</c>.</summary>
public sealed class KlarnaStatusCallbackBody
{
    /// <summary>Gets the id of the event, the same on every retry of one event.</summary>
    [JsonPropertyName("event_id")]
    public string? EventId { get; init; }

    /// <summary>Gets the session as it was when the event happened.</summary>
    [JsonPropertyName("session")]
    public KlarnaHppSession? Session { get; init; }
}
