namespace Hostpanel.Plugins.Klarna.Tests.Fixtures;

/// <summary>
/// Hands out a client that, like the host's plugin client, does not follow redirects, and records the client names
/// the plugin asked for.
/// </summary>
public sealed class StubHttpClientFactory : IHttpClientFactory
{
    /// <summary>Gets the names the plugin asked for, in order.</summary>
    public List<string> Names { get; } = [];

    /// <inheritdoc />
    public HttpClient CreateClient(string name)
    {
        Names.Add(name);
        return new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }, disposeHandler: true);
    }
}
