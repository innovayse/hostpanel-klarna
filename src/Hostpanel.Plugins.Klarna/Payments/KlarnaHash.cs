using System.Security.Cryptography;
using System.Text;

namespace Hostpanel.Plugins.Klarna.Payments;

/// <summary>SHA-256 of a text as lower case hex: safe as a store key part and as a token fingerprint.</summary>
internal static class KlarnaHash
{
    /// <summary>The length of a hex SHA-256 hash.</summary>
    public const int HexLength = 64;

    /// <summary>Hashes a text.</summary>
    /// <param name="text">The text, encoded as UTF-8.</param>
    /// <returns>The 64 character lower case hex hash.</returns>
    public static string Of(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }

    /// <summary>Tells whether a text has the shape of a hash this type writes.</summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> for 64 lower case hex characters.</returns>
    public static bool IsHash(string? text)
    {
        return text is { Length: HexLength } && text.All(c => char.IsAsciiDigit(c) || c is >= 'a' and <= 'f');
    }

    /// <summary>Compares a token with a stored hash in constant time.</summary>
    /// <param name="token">The token presented.</param>
    /// <param name="expectedHash">The stored hash.</param>
    /// <returns><see langword="true"/> when the token hashes to the stored value.</returns>
    public static bool Matches(string token, string expectedHash)
    {
        ArgumentNullException.ThrowIfNull(token);
        ArgumentNullException.ThrowIfNull(expectedHash);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Of(token)),
            Encoding.ASCII.GetBytes(expectedHash));
    }
}
