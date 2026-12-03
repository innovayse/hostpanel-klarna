using System.Security.Cryptography;

namespace Hostpanel.Plugins.Klarna.Payments;

/// <summary>
/// The one-time token put in the status callback address of one session, as Klarna's status callback guide asks,
/// because Klarna does not sign its callbacks. Only its hash is stored. A valid token only lets a caller ask the host to
/// read the order again; it can never mark a payment paid.
/// </summary>
internal static class KlarnaCallbackToken
{
    /// <summary>The random bytes in a token: 256 bits.</summary>
    private const int TokenBytes = 32;

    /// <summary>The length of a token in base64url without padding.</summary>
    public const int TokenLength = 43;

    /// <summary>Creates a new random token.</summary>
    /// <returns>The token, as base64url without padding.</returns>
    public static string Create()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(TokenBytes))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    /// <summary>Tells whether a text has the shape of a token, before it is hashed and compared.</summary>
    /// <param name="token">The text.</param>
    /// <returns><see langword="true"/> for 43 base64url characters.</returns>
    public static bool IsWellFormed(string? token)
    {
        return token is { Length: TokenLength } && token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
    }
}
