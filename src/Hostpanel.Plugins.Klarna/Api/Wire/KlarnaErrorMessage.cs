using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Api.Wire;

/// <summary>The error body of a refused Klarna call (schema <c>ErrorMessageDto</c>); only codes are read, never the messages.</summary>
public sealed class KlarnaErrorMessage
{
    /// <summary>Gets the Klarna error code.</summary>
    [JsonPropertyName("error_code")]
    public string? ErrorCode { get; init; }

    /// <summary>Gets the id Klarna support uses to find the call.</summary>
    [JsonPropertyName("correlation_id")]
    public string? CorrelationId { get; init; }
}
