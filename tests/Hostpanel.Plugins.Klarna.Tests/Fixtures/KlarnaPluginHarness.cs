using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.Store;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hostpanel.Plugins.Klarna.Tests.Fixtures;

/// <summary>
/// A <see cref="KlarnaPaymentPlugin"/> wired to a stub Klarna server, an in-memory plugin store and test settings for a
/// Swedish playground account. Dispose it to stop the server.
/// </summary>
public sealed class KlarnaPluginHarness : IAsyncDisposable
{
    /// <summary>The API username of the test settings.</summary>
    public const string Username = "PK12345_test";

    /// <summary>The API password of the test settings; a sample, not a real credential.</summary>
    public const string Password = "sample-password-not-real";

    /// <summary>The host's return address.</summary>
    public const string ReturnUrl = "https://panel.example/billing/return";

    /// <summary>The host's callback base for this plugin.</summary>
    public const string CallbackBaseUrl = "https://panel.example/api/plugins/klarna/callback";

    /// <summary>Initializes a new instance of the <see cref="KlarnaPluginHarness"/> class.</summary>
    /// <param name="server">The stub Klarna server.</param>
    /// <param name="store">The plugin store.</param>
    /// <param name="clients">The HTTP client factory.</param>
    /// <param name="plugin">The plugin under test.</param>
    private KlarnaPluginHarness(StubHttpServer server, InMemoryPluginStore store, StubHttpClientFactory clients, KlarnaPaymentPlugin plugin)
    {
        Server = server;
        Store = store;
        Clients = clients;
        Plugin = plugin;
    }

    /// <summary>Gets the stub Klarna server.</summary>
    public StubHttpServer Server { get; }

    /// <summary>Gets the plugin store.</summary>
    public InMemoryPluginStore Store { get; }

    /// <summary>Gets the HTTP client factory.</summary>
    public StubHttpClientFactory Clients { get; }

    /// <summary>Gets the plugin under test.</summary>
    public KlarnaPaymentPlugin Plugin { get; }

    /// <summary>Starts a stub server and builds the plugin against it.</summary>
    /// <returns>The harness.</returns>
    public static async Task<KlarnaPluginHarness> StartAsync()
    {
        var server = await StubHttpServer.StartAsync();
        var store = new InMemoryPluginStore();
        var clients = new StubHttpClientFactory();
        var plugin = new KlarnaPaymentPlugin(
            Configuration(),
            NullLogger<KlarnaPaymentPlugin>.Instance,
            clients,
            store,
            TimeProvider.System,
            server.BaseAddress);
        return new KlarnaPluginHarness(server, store, clients, plugin);
    }

    /// <summary>Builds the configuration the host would pass: only this plugin's settings, under their full keys.</summary>
    /// <param name="overrides">Values to change or remove (a <see langword="null"/> value removes the key).</param>
    /// <returns>The configuration.</returns>
    public static IConfiguration Configuration(IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["apiUsername"] = Username,
            ["apiPassword"] = Password,
            ["region"] = "eu",
            ["environment"] = "playground",
            ["purchaseCountry"] = "SE",
        };

        foreach (var (key, value) in overrides ?? new Dictionary<string, string?>())
        {
            values[key] = value;
        }

        return new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(pair => new KeyValuePair<string, string?>("integration:klarna:" + pair.Key, pair.Value)))
            .Build();
    }

    /// <summary>Builds the instruction the tests pay.</summary>
    /// <param name="callbackBaseUrl">The callback base the host passes.</param>
    /// <returns>The instruction.</returns>
    public static PaymentInstruction Instruction(string? callbackBaseUrl = CallbackBaseUrl)
    {
        return new PaymentInstruction(KlarnaReplies.OrderNumber, KlarnaReplies.Amount, ReturnUrl, "Hosting renewal", "sv")
        {
            CallbackBaseUrl = callbackBaseUrl,
        };
    }

    /// <summary>Scripts the two creation answers and creates the payment, so a test starts from an open session.</summary>
    /// <returns>The session.</returns>
    public async Task<PaymentSession> CreatePaymentAsync()
    {
        Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.PaymentSessionCreated);
        Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.HppSessionCreated);
        return await Plugin.CreatePaymentAsync(Instruction(), CancellationToken.None);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        return Server.DisposeAsync();
    }
}
