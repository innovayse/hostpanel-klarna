namespace Hostpanel.Plugins.Klarna.Tests.Fixtures;

/// <summary>One request <see cref="StubHttpServer"/> received.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="PathAndQuery">The path with its query string.</param>
/// <param name="Body">The request body.</param>
/// <param name="Authorization">The <c>Authorization</c> header, or <see langword="null"/>.</param>
/// <param name="IdempotencyKey">The <c>Klarna-Idempotency-Key</c> header, or <see langword="null"/>.</param>
public sealed record RecordedCall(string Method, string PathAndQuery, string Body, string? Authorization, string? IdempotencyKey);
