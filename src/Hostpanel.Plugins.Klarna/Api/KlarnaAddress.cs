using System.Diagnostics.CodeAnalysis;

namespace Hostpanel.Plugins.Klarna.Api;

/// <summary>The one check of an address the plugin sends to Klarna or passes on to the host.</summary>
internal static class KlarnaAddress
{
    /// <summary>The longest address accepted.</summary>
    public const int MaxLength = 2048;

    /// <summary>Tells whether a text is an absolute https address without user info, control characters or excess length.</summary>
    /// <param name="address">The text.</param>
    /// <returns><see langword="true"/> for such an address.</returns>
    public static bool IsHttps([NotNullWhen(true)] string? address)
    {
        return address is { Length: > 0 and <= MaxLength }
            && !address.Any(char.IsControl)
            && Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && string.IsNullOrEmpty(uri.UserInfo);
    }
}
