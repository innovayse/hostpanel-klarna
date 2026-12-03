using System.Net;
using System.Text;
using System.Text.Json;
using Hostpanel.Plugins.Klarna.Tests.Fixtures;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Store;
using Microsoft.AspNetCore.WebUtilities;

namespace Hostpanel.Plugins.Klarna.Tests.Callbacks;

/// <summary>
/// The Hosted Payment Page status callback is only a hint: a valid one asks the host to read the order once, and one
/// with a wrong token or reference is refused. No callback ever marks a payment paid.
/// </summary>
public sealed class StatusCallbackTests
{
    /// <summary>A valid callback asks the host to read the order, and does not mark anything paid itself.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Callback_Valid_AsksTheHostToReadTheOrder()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        await harness.CreatePaymentAsync();
        var (order, token) = CallbackQuery(harness);
        var host = new RecordingPaymentHostApi();

        var reply = await harness.Plugin.HandleAsync(Call(host, order, token, KlarnaReplies.StatusCallback("evt-1")), CancellationToken.None);

        reply.Status.Should().Be((int)HttpStatusCode.OK);
        host.Requested.Should().Equal(KlarnaReplies.HppSessionId);

        // Only the two creation calls reached Klarna: the callback itself reads nothing and decides nothing.
        harness.Server.Requests.Should().HaveCount(2);
    }

    /// <summary>A repeated callback for the same event is acknowledged without asking the host again.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Callback_Repeated_IsAcknowledgedOnce()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        await harness.CreatePaymentAsync();
        var (order, token) = CallbackQuery(harness);
        var host = new RecordingPaymentHostApi();

        var first = await harness.Plugin.HandleAsync(Call(host, order, token, KlarnaReplies.StatusCallback("evt-7")), CancellationToken.None);
        var second = await harness.Plugin.HandleAsync(Call(host, order, token, KlarnaReplies.StatusCallback("evt-7")), CancellationToken.None);

        first.Status.Should().Be((int)HttpStatusCode.OK);
        second.Status.Should().Be((int)HttpStatusCode.OK);
        host.Requested.Should().HaveCount(1);
    }

    /// <summary>A callback whose host read request fails is not remembered, so Klarna's retry is handled.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Callback_HostRequestFails_RetryIsHandledAgain()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        await harness.CreatePaymentAsync();
        var (order, token) = CallbackQuery(harness);
        var host = new RecordingPaymentHostApi { FailNext = 1 };
        var body = KlarnaReplies.StatusCallback("evt-9");

        var first = () => harness.Plugin.HandleAsync(Call(host, order, token, body), CancellationToken.None);
        await first.Should().ThrowAsync<InvalidOperationException>();
        var retry = await harness.Plugin.HandleAsync(Call(host, order, token, body), CancellationToken.None);

        retry.Status.Should().Be((int)HttpStatusCode.OK);
        host.Requested.Should().Equal(KlarnaReplies.HppSessionId);
    }

    /// <summary>A callback with a wrong token is refused and the host is not asked.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Callback_WrongToken_IsRefused()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        await harness.CreatePaymentAsync();
        var (order, _) = CallbackQuery(harness);
        var host = new RecordingPaymentHostApi();
        var forged = new string('A', 43);

        var reply = await harness.Plugin.HandleAsync(Call(host, order, forged, KlarnaReplies.StatusCallback("evt-2")), CancellationToken.None);

        reply.Status.Should().Be((int)HttpStatusCode.Forbidden);
        host.Requested.Should().BeEmpty();
    }

    /// <summary>A valid token used with another session in the body (a wrong reference) is refused.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Callback_WrongSessionReference_IsRefused()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        await harness.CreatePaymentAsync();
        var (order, token) = CallbackQuery(harness);
        var host = new RecordingPaymentHostApi();
        var body = KlarnaReplies.StatusCallback("evt-3", sessionId: "11111111-2222-3333-4444-555555555555");

        var reply = await harness.Plugin.HandleAsync(Call(host, order, token, body), CancellationToken.None);

        reply.Status.Should().Be((int)HttpStatusCode.Forbidden);
        host.Requested.Should().BeEmpty();
    }

    /// <summary>A callback for an order the plugin does not know is refused.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Callback_UnknownOrder_IsRefused()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        await harness.CreatePaymentAsync();
        var (_, token) = CallbackQuery(harness);
        var host = new RecordingPaymentHostApi();

        var reply = await harness.Plugin.HandleAsync(Call(host, new string('0', 64), token, KlarnaReplies.StatusCallback("evt-4")), CancellationToken.None);

        reply.Status.Should().Be((int)HttpStatusCode.Forbidden);
        host.Requested.Should().BeEmpty();
    }

    /// <summary>A body that is not the callback shape is refused after the token check.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Callback_InvalidBody_IsRefused()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        await harness.CreatePaymentAsync();
        var (order, token) = CallbackQuery(harness);
        var host = new RecordingPaymentHostApi();

        var reply = await harness.Plugin.HandleAsync(Call(host, order, token, "not json"), CancellationToken.None);

        reply.Status.Should().Be((int)HttpStatusCode.BadRequest);
        host.Requested.Should().BeEmpty();
    }

    /// <summary>Reads the order hash and token from the status callback address the plugin registered with Klarna.</summary>
    /// <param name="harness">The harness after a payment was created.</param>
    /// <returns>The two query values.</returns>
    private static (string Order, string Token) CallbackQuery(KlarnaPluginHarness harness)
    {
        using var hpp = JsonDocument.Parse(harness.Server.Requests[1].Body);
        var address = new Uri(hpp.RootElement.GetProperty("merchant_urls").GetProperty("status_update").GetString()!);
        var query = QueryHelpers.ParseQuery(address.Query);
        return (query["order"].ToString(), query["token"].ToString());
    }

    /// <summary>Builds the call the host forwards for a status callback.</summary>
    /// <param name="host">The host API of the call.</param>
    /// <param name="order">The <c>order</c> query value.</param>
    /// <param name="token">The <c>token</c> query value.</param>
    /// <param name="body">The JSON body.</param>
    /// <returns>The call.</returns>
    private static PluginCall Call(RecordingPaymentHostApi host, string order, string token, string body)
    {
        return new PluginCall
        {
            Area = PluginArea.Callback,
            Method = PluginRouteMethod.Post,
            Route = "/status",
            Language = "en",
            Caller = new PluginCaller { UserRef = "anonymous" },
            Host = host,
            Store = new InMemoryPluginStore(),
            Query = new Dictionary<string, IReadOnlyList<string>>
            {
                ["order"] = [order],
                ["token"] = [token],
            },
            Body = Encoding.UTF8.GetBytes(body),
            ContentType = "application/json",
        };
    }
}
