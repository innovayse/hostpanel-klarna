using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Api.Wire;

/// <summary>The addresses the Hosted Payment Page sends the payer and its status callbacks to (schema <c>MerchantUrlsV1</c>).</summary>
public sealed class KlarnaHppMerchantUrls
{
    /// <summary>Gets where the payer lands after a completed payment.</summary>
    [JsonPropertyName("success")]
    public required string Success { get; init; }

    /// <summary>Gets where the payer lands after cancelling.</summary>
    [JsonPropertyName("cancel")]
    public required string Cancel { get; init; }

    /// <summary>Gets where the payer lands after pressing back.</summary>
    [JsonPropertyName("back")]
    public required string Back { get; init; }

    /// <summary>Gets where the payer lands after a failed payment.</summary>
    [JsonPropertyName("failure")]
    public required string Failure { get; init; }

    /// <summary>Gets where the payer lands after an error.</summary>
    [JsonPropertyName("error")]
    public required string Error { get; init; }

    /// <summary>Gets the status callback address, or <see langword="null"/> when the host gave no callback base.</summary>
    [JsonPropertyName("status_update")]
    public string? StatusUpdate { get; init; }
}
