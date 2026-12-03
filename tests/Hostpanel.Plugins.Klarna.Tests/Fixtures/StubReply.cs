using System.Net;

namespace Hostpanel.Plugins.Klarna.Tests.Fixtures;

/// <summary>One scripted answer of <see cref="StubHttpServer"/>.</summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Body">The body.</param>
/// <param name="ContentType">The media type of the body.</param>
public sealed record StubReply(HttpStatusCode Status, string Body, string ContentType = "application/json")
{
    /// <summary>Gets the response headers to add, or <see langword="null"/> for none.</summary>
    public IReadOnlyDictionary<string, string>? Headers { get; init; }
}
