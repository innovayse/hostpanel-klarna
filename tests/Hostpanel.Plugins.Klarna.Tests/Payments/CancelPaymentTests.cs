using System.Net;
using Hostpanel.Plugins.Klarna.Tests.Fixtures;
using Hostpanel.Sdk.Plugins.Enums;

namespace Hostpanel.Plugins.Klarna.Tests.Payments;

/// <summary>Cancelling an open payment disables its Hosted Payment Page session.</summary>
public sealed class CancelPaymentTests
{
    /// <summary>An open session is disabled.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Cancel_OpenSession_DisablesIt()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.HppSession("WAITING"));
        harness.Server.Enqueue(new StubReply(HttpStatusCode.NoContent, string.Empty));

        var result = await harness.Plugin.CancelPaymentAsync(session.GatewayOrderId, CancellationToken.None);

        result.Outcome.Should().Be(PaymentCancelOutcome.Cancelled);
        harness.Server.Requests[^1].Method.Should().Be("DELETE");
        harness.Server.Requests[^1].PathAndQuery.Should().Be("/hpp/v1/sessions/" + KlarnaReplies.HppSessionId);
    }

    /// <summary>A completed session cannot be cancelled; a refund is the way back.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Cancel_CompletedSession_IsNotCancellable()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.HppSessionCompleted);

        var result = await harness.Plugin.CancelPaymentAsync(session.GatewayOrderId, CancellationToken.None);

        result.Outcome.Should().Be(PaymentCancelOutcome.NotCancellable);
        harness.Server.Requests.Should().NotContain(call => call.Method == "DELETE");
    }

    /// <summary>A session already ended answers already cancelled, so a repeated cancel never fails.</summary>
    /// <param name="hppStatus">The session status.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData("DISABLED")]
    [InlineData("CANCELLED")]
    public async Task Cancel_EndedSession_IsAlreadyCancelled(string hppStatus)
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.HppSession(hppStatus));

        var result = await harness.Plugin.CancelPaymentAsync(session.GatewayOrderId, CancellationToken.None);

        result.Outcome.Should().Be(PaymentCancelOutcome.AlreadyCancelled);
    }
}
