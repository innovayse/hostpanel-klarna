using System.Net;
using System.Text.Json;
using Hostpanel.Plugins.Klarna.Tests.Fixtures;
using Hostpanel.Sdk.Plugins.Payment;

namespace Hostpanel.Plugins.Klarna.Tests.Payments;

/// <summary>Refunds through the Order Management API, keyed by the host's refund id.</summary>
public sealed class RefundTests
{
    /// <summary>The Klarna refund id the replies use.</summary>
    private const string KlarnaRefundId = "b2cb4f1b-3a2a-4a0e-9d0e-2b6b8c1f6a11";

    /// <summary>A partial refund is sent with the refund id as idempotency key and reference, and answers Klarna's id.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Refund_Partial_SendsIdempotentRefund_AndAnswersTheRefundId()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.Order());
        harness.Server.Enqueue(new StubReply(HttpStatusCode.Created, string.Empty)
        {
            Headers = new Dictionary<string, string>
            {
                ["Refund-Id"] = KlarnaRefundId,
                ["Location"] = "/ordermanagement/v1/orders/" + KlarnaReplies.OrderId + "/refunds/" + KlarnaRefundId,
            },
        });
        var instruction = new RefundInstruction(session.GatewayOrderId, 2_500, "refund-42", 0) { TransactionId = KlarnaReplies.OrderId };

        var reference = await harness.Plugin.RefundAsync(instruction, CancellationToken.None);

        reference.Should().Be(KlarnaRefundId);
        var post = harness.Server.Requests[^1];
        post.Method.Should().Be("POST");
        post.PathAndQuery.Should().Be("/ordermanagement/v1/orders/" + KlarnaReplies.OrderId + "/refunds");
        post.IdempotencyKey.Should().Be("refund-42");
        using var body = JsonDocument.Parse(post.Body);
        body.RootElement.GetProperty("refunded_amount").GetInt64().Should().Be(2_500);
        body.RootElement.GetProperty("reference").GetString().Should().Be("refund-42");
    }

    /// <summary>A repeated refund id that Klarna already holds answers the earlier refund and sends nothing.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Refund_Repeated_AnswersTheEarlierRefundWithoutRefundingAgain()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        var refunds = $$"""[ { "refund_id": "{{KlarnaRefundId}}", "refunded_amount": 2500, "reference": "refund-42" } ]""";
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.Order(refundedAmount: 2_500, refundsJson: refunds));
        var instruction = new RefundInstruction(session.GatewayOrderId, 2_500, "refund-42", 0) { TransactionId = KlarnaReplies.OrderId };

        var reference = await harness.Plugin.RefundAsync(instruction, CancellationToken.None);

        reference.Should().Be(KlarnaRefundId);
        harness.Server.Requests.Count(call => call.PathAndQuery.EndsWith("/refunds", StringComparison.Ordinal)).Should().Be(0);
    }

    /// <summary>Without a transaction id the order is found through the session.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Refund_WithoutTransactionId_FindsTheOrderThroughTheSession()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.HppSessionCompleted);
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.Order());
        harness.Server.Enqueue(new StubReply(HttpStatusCode.Created, string.Empty)
        {
            Headers = new Dictionary<string, string> { ["Refund-Id"] = KlarnaRefundId },
        });

        var reference = await harness.Plugin.RefundAsync(
            new RefundInstruction(session.GatewayOrderId, KlarnaReplies.Amount, "refund-full", 0),
            CancellationToken.None);

        reference.Should().Be(KlarnaRefundId);
    }

    /// <summary>A refund above what is still refundable is refused before it is sent.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Refund_AboveRefundable_IsRefusedWithoutSending()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.Order(refundedAmount: 10_000));
        var instruction = new RefundInstruction(session.GatewayOrderId, 5_000, "refund-43", 10_000) { TransactionId = KlarnaReplies.OrderId };

        var act = () => harness.Plugin.RefundAsync(instruction, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        harness.Server.Requests.Count(call => call.Method == "POST" && call.PathAndQuery.EndsWith("/refunds", StringComparison.Ordinal))
            .Should().Be(0);
    }

    /// <summary>A refund in a currency other than the market currency, or of an order in one, is refused without sending.</summary>
    /// <param name="instructionCurrency">The currency of the instruction, or <see langword="null"/>.</param>
    /// <param name="orderCurrency">The currency of the order Klarna holds.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData("978", "SEK")]
    [InlineData(null, "EUR")]
    public async Task Refund_OtherCurrency_IsRefusedWithoutSending(string? instructionCurrency, string orderCurrency)
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.Order(currency: orderCurrency));
        var instruction = new RefundInstruction(session.GatewayOrderId, 100, "refund-45", 0)
        {
            TransactionId = KlarnaReplies.OrderId,
            Currency = instructionCurrency,
        };

        var act = () => harness.Plugin.RefundAsync(instruction, CancellationToken.None);

        await act.Should().ThrowAsync<Exception>();
        harness.Server.Requests.Count(call => call.Method == "POST" && call.PathAndQuery.EndsWith("/refunds", StringComparison.Ordinal))
            .Should().Be(0);
    }

    /// <summary>A refund that Klarna could not answer is retried with the same idempotency key.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Refund_RetriedAfterFailure_SendsTheSameIdempotencyKey()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        var instruction = new RefundInstruction(session.GatewayOrderId, 2_500, "refund-46", 0) { TransactionId = KlarnaReplies.OrderId };
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.Order());
        harness.Server.Enqueue(HttpStatusCode.ServiceUnavailable, KlarnaReplies.Error("SERVICE_UNAVAILABLE"));
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.Order());
        harness.Server.Enqueue(new StubReply(HttpStatusCode.Created, string.Empty)
        {
            Headers = new Dictionary<string, string> { ["Refund-Id"] = KlarnaRefundId },
        });

        var first = () => harness.Plugin.RefundAsync(instruction, CancellationToken.None);
        await first.Should().ThrowAsync<Exception>();
        var reference = await harness.Plugin.RefundAsync(instruction, CancellationToken.None);

        reference.Should().Be(KlarnaRefundId);
        var posts = harness.Server.Requests.Where(call => call.Method == "POST" && call.PathAndQuery.EndsWith("/refunds", StringComparison.Ordinal)).ToList();
        posts.Should().HaveCount(2);
        posts.Select(post => post.IdempotencyKey).Should().OnlyContain(key => key == "refund-46");
    }

    /// <summary>A transaction id that points at another payment's order is refused.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Refund_OrderOfAnotherPayment_IsRefused()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var session = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.Order(reference: "INV-OTHER"));
        var instruction = new RefundInstruction(session.GatewayOrderId, 100, "refund-44", 0) { TransactionId = KlarnaReplies.OrderId };

        var act = () => harness.Plugin.RefundAsync(instruction, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
