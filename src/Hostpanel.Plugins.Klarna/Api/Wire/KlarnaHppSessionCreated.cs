using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Api.Wire;

/// <summary>The answer of <c>POST /hpp/v1/sessions</c> (schema <c>SessionCreationResponseV1</c>); only the id and the redirect are read.</summary>
public sealed class KlarnaHppSessionCreated
{
    /// <summary>Gets the Hosted Payment Page session id.</summary>
    [JsonPropertyName("session_id")]
    public string? SessionId { get; init; }

    /// <summary>Gets the page the payer is sent to.</summary>
    [JsonPropertyName("redirect_url")]
    public string? RedirectUrl { get; init; }
}
