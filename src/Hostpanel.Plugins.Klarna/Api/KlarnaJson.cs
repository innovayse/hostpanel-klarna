using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hostpanel.Plugins.Klarna.Api;

/// <summary>The one set of JSON options every Klarna body is written and read with.</summary>
internal static class KlarnaJson
{
    /// <summary>
    /// Gets the options: property names come from the <c>JsonPropertyName</c> attributes of the wire types, a
    /// <see langword="null"/> member is left out, and unknown members of an answer are ignored, as Klarna adds members.
    /// </summary>
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.General)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = false,
        MaxDepth = 16,
    };
}
