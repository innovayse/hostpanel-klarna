using System.Net;
using System.Text;
using System.Text.Json;
using Hostpanel.Plugins.Klarna.Api;
using Hostpanel.Plugins.Klarna.Tests.Fixtures;
using Hostpanel.Sdk.Plugins.Enums;

namespace Hostpanel.Plugins.Klarna.Tests.Payments;

/// <summary>Creating a payment: the Klarna Payments session, the Hosted Payment Page session and the retry rule.</summary>
public sealed class CreatePaymentTests
{
    /// <summary>A payment becomes a Klarna Payments session paid on a capture-order hosted page, and the page is returned.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task CreatePayment_CreatesBothSessions_AndReturnsTheHostedPage()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();

        var session = await harness.CreatePaymentAsync();

        session.GatewayOrderId.Should().Be(KlarnaReplies.HppSessionId);
        session.RedirectUrl.Should().Be(KlarnaReplies.RedirectUrl);
        session.Kind.Should().Be(PaymentSessionKind.Redirect);

        var calls = harness.Server.Requests;
        calls.Should().HaveCount(2);
        calls[0].Method.Should().Be("POST");
        calls[0].PathAndQuery.Should().Be("/payments/v1/sessions");
        calls[1].Method.Should().Be("POST");
        calls[1].PathAndQuery.Should().Be("/hpp/v1/sessions");

        var expectedAuth = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(
            KlarnaPluginHarness.Username + ":" + KlarnaPluginHarness.Password));
        calls.Should().OnlyContain(call => call.Authorization == expectedAuth);
        harness.Clients.Names.Should().OnlyContain(name => name == "klarna");

        using var kp = JsonDocument.Parse(calls[0].Body);
        kp.RootElement.GetProperty("purchase_country").GetString().Should().Be("SE");
        kp.RootElement.GetProperty("purchase_currency").GetString().Should().Be("SEK");
        kp.RootElement.GetProperty("locale").GetString().Should().Be("sv-SE");
        kp.RootElement.GetProperty("order_amount").GetInt64().Should().Be(KlarnaReplies.Amount);
        kp.RootElement.GetProperty("merchant_reference1").GetString().Should().Be(KlarnaReplies.OrderNumber);
        kp.RootElement.GetProperty("intent").GetString().Should().Be("buy");
        var line = kp.RootElement.GetProperty("order_lines")[0];
        line.GetProperty("total_amount").GetInt64().Should().Be(KlarnaReplies.Amount);
        line.GetProperty("unit_price").GetInt64().Should().Be(KlarnaReplies.Amount);
        line.GetProperty("quantity").GetInt64().Should().Be(1);

        using var hpp = JsonDocument.Parse(calls[1].Body);
        hpp.RootElement.GetProperty("payment_session_url").GetString()
            .Should().Be(new Uri(harness.Server.BaseAddress, "payments/v1/sessions/" + KlarnaReplies.PaymentSessionId).AbsoluteUri);
        hpp.RootElement.GetProperty("options").GetProperty("place_order_mode").GetString().Should().Be("CAPTURE_ORDER");
        var urls = hpp.RootElement.GetProperty("merchant_urls");
        urls.GetProperty("success").GetString().Should().Be(KlarnaPluginHarness.ReturnUrl);
        urls.GetProperty("status_update").GetString()
            .Should().StartWith(KlarnaPluginHarness.CallbackBaseUrl + "/status?order=")
            .And.Contain("&token=");
    }

    /// <summary>The secrets never reach a request body.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task CreatePayment_NeverSendsThePasswordInABody()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();

        await harness.CreatePaymentAsync();

        harness.Server.Requests.Should().OnlyContain(call => !call.Body.Contains(KlarnaPluginHarness.Password));
    }

    /// <summary>A retried creation for the same order number answers the open session and creates nothing new.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task CreatePayment_Retried_ReturnsTheOpenSessionWithoutCreatingAnother()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var first = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.HppSession("IN_PROGRESS"));

        var second = await harness.Plugin.CreatePaymentAsync(KlarnaPluginHarness.Instruction(), CancellationToken.None);

        second.GatewayOrderId.Should().Be(first.GatewayOrderId);
        second.RedirectUrl.Should().Be(first.RedirectUrl);
        harness.Server.Requests.Should().HaveCount(3);
        harness.Server.Requests[2].Method.Should().Be("GET");
        harness.Server.Requests[2].PathAndQuery.Should().Be("/hpp/v1/sessions/" + KlarnaReplies.HppSessionId);
    }

    /// <summary>A retried creation after the session was paid answers the same session, so the payer is never charged twice.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task CreatePayment_RetriedAfterCompletion_ReturnsTheCompletedSession()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var first = await harness.CreatePaymentAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.HppSessionCompleted);

        var second = await harness.Plugin.CreatePaymentAsync(KlarnaPluginHarness.Instruction(), CancellationToken.None);

        second.GatewayOrderId.Should().Be(first.GatewayOrderId);
        harness.Server.Requests.Count(call => call.Method == "POST").Should().Be(2);
    }

    /// <summary>Without a callback base from the host no status callback is registered.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task CreatePayment_WithoutCallbackBase_RegistersNoStatusCallback()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.PaymentSessionCreated);
        harness.Server.Enqueue(HttpStatusCode.OK, KlarnaReplies.HppSessionCreated);

        await harness.Plugin.CreatePaymentAsync(KlarnaPluginHarness.Instruction(callbackBaseUrl: null), CancellationToken.None);

        using var hpp = JsonDocument.Parse(harness.Server.Requests[1].Body);
        hpp.RootElement.GetProperty("merchant_urls").TryGetProperty("status_update", out _).Should().BeFalse();
    }

    /// <summary>An instruction Klarna cannot take is refused before any call.</summary>
    /// <param name="amount">The amount.</param>
    /// <param name="returnUrl">The return address.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData(0L, KlarnaPluginHarness.ReturnUrl)]
    [InlineData(100_000_001L, KlarnaPluginHarness.ReturnUrl)]
    [InlineData(100L, "http://panel.example/return")]
    [InlineData(100L, "https://user:pass@panel.example/return")]
    public async Task CreatePayment_InvalidInstruction_IsRefusedWithoutCallingKlarna(long amount, string returnUrl)
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var instruction = KlarnaPluginHarness.Instruction() with { AmountMinor = amount, ReturnUrl = returnUrl };

        var act = () => harness.Plugin.CreatePaymentAsync(instruction, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>An instruction in a currency other than the market currency is refused before any call.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task CreatePayment_OtherCurrency_IsRefusedWithoutCallingKlarna()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        var instruction = KlarnaPluginHarness.Instruction() with { Currency = "978" };

        var act = () => harness.Plugin.CreatePaymentAsync(instruction, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        harness.Server.Requests.Should().BeEmpty();
    }

    /// <summary>The order amount, tax and currency sent to Klarna equal the one order line, in minor units.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task CreatePayment_OrderAmount_EqualsTheSumOfTheLines()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        await harness.CreatePaymentAsync();

        using var body = JsonDocument.Parse(harness.Server.Requests[0].Body);
        var root = body.RootElement;
        var lines = root.GetProperty("order_lines").EnumerateArray().ToList();

        root.GetProperty("order_amount").GetInt64().Should().Be(KlarnaReplies.Amount);
        lines.Sum(line => line.GetProperty("total_amount").GetInt64()).Should().Be(root.GetProperty("order_amount").GetInt64());
        lines.Sum(line => line.GetProperty("total_tax_amount").GetInt64()).Should().Be(root.GetProperty("order_tax_amount").GetInt64());
        lines.Should().OnlyContain(line => line.GetProperty("quantity").GetInt64() * line.GetProperty("unit_price").GetInt64()
            == line.GetProperty("total_amount").GetInt64());
        root.GetProperty("purchase_currency").GetString().Should().Be("SEK");
        root.GetProperty("purchase_country").GetString().Should().Be("SE");
    }

    /// <summary>A refused session fails the creation without Klarna's message text.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task CreatePayment_KlarnaRefuses_ThrowsWithoutKlarnasMessage()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();
        harness.Server.Enqueue(HttpStatusCode.BadRequest, KlarnaReplies.Error("BAD_VALUE"));

        var act = () => harness.Plugin.CreatePaymentAsync(KlarnaPluginHarness.Instruction(), CancellationToken.None);

        var thrown = await act.Should().ThrowAsync<KlarnaApiException>();
        thrown.Which.ErrorCode.Should().Be("BAD_VALUE");
        thrown.Which.Message.Should().NotContain("must never be copied");
    }

    /// <summary>The plugin charges only in the configured market's currency.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task AcceptsCurrency_AcceptsOnlyTheMarketCurrency()
    {
        await using var harness = await KlarnaPluginHarness.StartAsync();

        harness.Plugin.CurrencyCode.Should().Be("752");
        harness.Plugin.AcceptsCurrency("752").Should().BeTrue();
        harness.Plugin.AcceptsCurrency("978").Should().BeFalse();
        harness.Plugin.AcceptsCurrency("840").Should().BeFalse();
    }
}
