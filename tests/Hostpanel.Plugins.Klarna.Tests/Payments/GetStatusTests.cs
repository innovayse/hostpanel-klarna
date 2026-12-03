using System.Net;
using Hostpanel.Plugins.Klarna.Tests.Fixtures;
using Hostpanel.Sdk.Plugins.Enums;

namespace Hostpanel.Plugins.Klarna.Tests.Payments;

/// <summary>
/// Reading a payment: a payment is paid only when the order read from Klarna matches what was asked for, and every
/// unknown or unreachable case is reported as not paid.
/// </summary>
public sealed class GetStatusTests
{
    /// <summary>A completed session whose captured order matches is paid, with the order id, amount and currency.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task GetStatus_CompletedAndCapturedMatchingOrder_IsPaid()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.HppSessionCompleted);
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.Order());

        var status = await harness.Plugin.GetStatusAsync(session.GatewayOrderId, CancellationToken.None);

        status.State.Should().Be(GatewayPaymentState.Paid);
        status.TransactionId.Should().Be(KlarnaReplies.OrderId);
        status.AmountMinor.Should().Be(KlarnaReplies.Amount);
        status.Currency.Should().Be("752");
        harness.Server.Requests[^1].PathAndQuery.Should().Be("/ordermanagement/v1/orders/" + KlarnaReplies.OrderId);
    }

    /// <summary>A session still on the page is pending.</summary>
    /// <param name="hppStatus">The session status.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData("WAITING")]
    [InlineData("IN_PROGRESS")]
    [InlineData("BACK")]
    [InlineData("MANUAL_ID_CHECK")]
    [InlineData("SOMETHING_NEW")]
    public async Task GetStatus_OpenSession_IsPending(string hppStatus)
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.HppSession(hppStatus));

        var status = await harness.Plugin.GetStatusAsync(session.GatewayOrderId, CancellationToken.None);

        status.State.Should().Be(GatewayPaymentState.Pending);
        status.TransactionId.Should().BeNull();
    }

    /// <summary>A failed, cancelled, disabled, timed out or errored session is declined.</summary>
    /// <param name="hppStatus">The session status.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData("FAILED")]
    [InlineData("CANCELLED")]
    [InlineData("DISABLED")]
    [InlineData("TIMEOUT")]
    [InlineData("ERROR")]
    public async Task GetStatus_EndedSession_IsDeclined(string hppStatus)
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.HppSession(hppStatus));

        var status = await harness.Plugin.GetStatusAsync(session.GatewayOrderId, CancellationToken.None);

        status.State.Should().Be(GatewayPaymentState.Declined);
    }

    /// <summary>An order that is not the one asked for is never paid, whatever its status.</summary>
    /// <param name="amount">The order amount Klarna reports.</param>
    /// <param name="currency">The currency Klarna reports.</param>
    /// <param name="reference">The merchant reference Klarna reports.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData(12_400L, "SEK", KlarnaReplies.OrderNumber)]
    [InlineData(KlarnaReplies.Amount, "EUR", KlarnaReplies.OrderNumber)]
    [InlineData(KlarnaReplies.Amount, "SEK", "INV-9999")]
    public async Task GetStatus_OrderDoesNotMatch_IsNotPaid(long amount, string currency, string reference)
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.HppSessionCompleted);
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.Order(amount: amount, currency: currency, reference: reference));

        var status = await harness.Plugin.GetStatusAsync(session.GatewayOrderId, CancellationToken.None);

        status.State.Should().Be(GatewayPaymentState.Declined);
        status.RawStatus.Should().Be("MISMATCH");
    }

    /// <summary>An order still in the fraud check, or authorized and not captured, is pending.</summary>
    /// <param name="orderStatus">The order status.</param>
    /// <param name="fraudStatus">The fraud status.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData("CAPTURED", "PENDING")]
    [InlineData("AUTHORIZED", "ACCEPTED")]
    public async Task GetStatus_OrderNotSettled_IsPending(string orderStatus, string fraudStatus)
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.HppSessionCompleted);
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.Order(status: orderStatus, fraudStatus: fraudStatus));

        var status = await harness.Plugin.GetStatusAsync(session.GatewayOrderId, CancellationToken.None);

        status.State.Should().Be(GatewayPaymentState.Pending);
    }

    /// <summary>A rejected or cancelled order is declined.</summary>
    /// <param name="orderStatus">The order status.</param>
    /// <param name="fraudStatus">The fraud status.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData("AUTHORIZED", "REJECTED")]
    [InlineData("CANCELLED", "ACCEPTED")]
    public async Task GetStatus_OrderRejectedOrCancelled_IsDeclined(string orderStatus, string fraudStatus)
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.HppSessionCompleted);
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.Order(status: orderStatus, fraudStatus: fraudStatus));

        var status = await harness.Plugin.GetStatusAsync(session.GatewayOrderId, CancellationToken.None);

        status.State.Should().Be(GatewayPaymentState.Declined);
    }

    /// <summary>When Klarna cannot answer, the payment is reported as not paid, never as paid.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task GetStatus_KlarnaUnavailable_IsPendingNotPaid()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.ServiceUnavailable, KlarnaReplies.Error("TEMPORARY_UNAVAILABLE"));

        var status = await harness.Plugin.GetStatusAsync(session.GatewayOrderId, CancellationToken.None);

        status.State.Should().Be(GatewayPaymentState.Pending);
        status.RawStatus.Should().Be("UNREACHABLE");
    }

    /// <summary>An answer that is not JSON is reported as not paid.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task GetStatus_UnreadableAnswer_IsPendingNotPaid()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(new StubReply(HttpStatusCode.OK, "<html>status: COMPLETED</html>", "text/html"));

        var status = await harness.Plugin.GetStatusAsync(session.GatewayOrderId, CancellationToken.None);

        status.State.Should().Be(GatewayPaymentState.Pending);
    }

    /// <summary>A session the plugin never created cannot be verified, so it is not paid and Klarna is not asked.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task GetStatus_UnknownSession_IsPendingWithoutCallingKlarna()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();

        var status = await harness.Plugin.GetStatusAsync("not-a-session-of-this-plugin", CancellationToken.None);

        status.State.Should().Be(GatewayPaymentState.Pending);
        status.RawStatus.Should().Be("UNVERIFIABLE");
        harness.Server.Requests.Should().BeEmpty();
    }
}
