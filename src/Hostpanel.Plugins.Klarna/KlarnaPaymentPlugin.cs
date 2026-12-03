using Hostpanel.Plugins.Klarna.Api;
using Hostpanel.Plugins.Klarna.Api.Wire;
using Hostpanel.Plugins.Klarna.Callbacks;
using Hostpanel.Plugins.Klarna.Configuration;
using Hostpanel.Plugins.Klarna.Payments;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.Store;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Hostpanel.Plugins.Klarna;

/// <summary>
/// Klarna payment gateway through the Hosted Payment Page. A payment is a Klarna Payments session paid on a Hosted
/// Payment Page session in <c>CAPTURE_ORDER</c> mode, so the page places and captures the order. The Hosted Payment Page
/// session id is the gateway order id the host keeps. Klarna's redirects and callbacks are not signed, so a payment is
/// reported paid only after the order read from the Klarna API matches the reference, amount and currency this plugin
/// asked for; when Klarna cannot be reached or an answer cannot be verified the payment is reported as not paid.
/// </summary>
public sealed class KlarnaPaymentPlugin : PaymentGatewayBase, IPaymentCancelPlugin, IPluginEndpoints
{
    /// <summary>The longest refund id the host sends.</summary>
    private const int MaxRefundIdLength = 64;

    /// <summary>The checked account settings.</summary>
    private readonly KlarnaSettings _settings;

    /// <summary>The Klarna API calls.</summary>
    private readonly KlarnaApiClient _api;

    /// <summary>What the plugin asked Klarna for, per payment.</summary>
    private readonly KlarnaPaymentRecords _records;

    /// <summary>Answers the status callback.</summary>
    private readonly KlarnaStatusCallbackHandler _callbacks;

    /// <summary>Initializes a new instance of the <see cref="KlarnaPaymentPlugin"/> class; the host calls it.</summary>
    /// <param name="configuration">This plugin's settings.</param>
    /// <param name="logger">The host's logger.</param>
    /// <param name="clients">The host's HTTP clients; this plugin uses the one named after its id.</param>
    /// <param name="store">The plugin wide store the host provides.</param>
    /// <exception cref="InvalidOperationException">A setting is missing or not valid.</exception>
    public KlarnaPaymentPlugin(
        IConfiguration configuration,
        ILogger<KlarnaPaymentPlugin> logger,
        IHttpClientFactory clients,
        IPluginStore store)
        : this(configuration, logger, clients, store, TimeProvider.System, null)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="KlarnaPaymentPlugin"/> class with a clock and an API origin.</summary>
    /// <param name="configuration">This plugin's settings.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="clients">The HTTP clients.</param>
    /// <param name="store">The plugin wide store.</param>
    /// <param name="timeProvider">The clock of the call deadlines.</param>
    /// <param name="apiOrigin">
    /// The Klarna origin to call instead of the one the settings choose; tests pass a local stub server. <see langword="null"/>
    /// uses the published Klarna address of the configured region and environment.
    /// </param>
    /// <exception cref="InvalidOperationException">A setting is missing or not valid.</exception>
    internal KlarnaPaymentPlugin(
        IConfiguration configuration,
        ILogger<KlarnaPaymentPlugin> logger,
        IHttpClientFactory clients,
        IPluginStore store,
        TimeProvider timeProvider,
        Uri? apiOrigin)
        : base(KlarnaSettingKeys.PluginId, configuration, logger)
    {
        ArgumentNullException.ThrowIfNull(clients);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _settings = KlarnaSettings.Read(GetConfig);
        var origin = apiOrigin ?? KlarnaApiBase.For(_settings.Market.Region, _settings.Environment);
        _api = new KlarnaApiClient(clients, origin, _settings, timeProvider);
        _records = new KlarnaPaymentRecords(store);
        _callbacks = new KlarnaStatusCallbackHandler(_records, logger);
    }

    /// <inheritdoc />
    public string CurrencyCode => _settings.Market.CurrencyNumeric;

    /// <summary>
    /// Whether this plugin charges in a currency: only the one currency Klarna supports for the configured purchase
    /// country, because a Klarna account charges each country in its own currency.
    /// </summary>
    /// <param name="currencyNumeric">ISO 4217 numeric code of the invoice currency.</param>
    /// <returns><see langword="true"/> for the configured market's currency.</returns>
    public bool AcceptsCurrency(string currencyNumeric)
    {
        return string.Equals(currencyNumeric, _settings.Market.CurrencyNumeric, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        KlarnaSessionFactory.Validate(instruction);
        EnsureMarketCurrency(instruction.Currency, nameof(instruction));
        var market = _settings.Market;

        // The order number is the idempotency key: a retried creation answers the session already open for it.
        var existing = await _records.FindByOrderNumberAsync(instruction.OrderNumber, ct);
        if (existing is not null)
        {
            if (existing.AmountMinor != instruction.AmountMinor
                || !string.Equals(existing.CurrencyAlpha, market.CurrencyAlpha, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The order number was already used for another amount or currency.");
            }

            var session = await _api.GetHppSessionAsync(existing.HppSessionId, ct);
            var state = session is null ? null : KlarnaStatusMapper.MapOpenSession(session);
            if (session is not null && state?.State != GatewayPaymentState.Declined)
            {
                return new PaymentSession(existing.HppSessionId, existing.RedirectUrl);
            }
        }

        var paymentSessionId = await _api.CreatePaymentSessionAsync(KlarnaSessionFactory.PaymentSession(instruction, market), ct);
        var token = KlarnaCallbackToken.Create();
        var callback = KlarnaSessionFactory.StatusCallbackAddress(instruction.CallbackBaseUrl, instruction.OrderNumber, token);
        if (callback is null)
        {
            Logger.LogInformation("Klarna payment created without a status callback: the host gave no https callback base");
        }

        var page = await _api.CreateHppSessionAsync(
            KlarnaSessionFactory.HostedPage(_api.PaymentSessionAddress(paymentSessionId), instruction.ReturnUrl, callback),
            ct);

        await _records.SaveAsync(
            new KlarnaPaymentRecord
            {
                OrderNumber = instruction.OrderNumber,
                AmountMinor = instruction.AmountMinor,
                CurrencyAlpha = market.CurrencyAlpha,
                HppSessionId = page.SessionId,
                RedirectUrl = page.RedirectUrl,
                CallbackTokenHash = callback is null ? null : KlarnaHash.Of(token),
            },
            ct);

        return new PaymentSession(page.SessionId, page.RedirectUrl);
    }

    /// <inheritdoc />
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        var expected = await _records.FindBySessionAsync(gatewayOrderId, ct);
        if (expected is null)
        {
            // Without the record there is nothing to compare Klarna's answer with, so it is never reported paid.
            Logger.LogWarning("Klarna payment status not verifiable: no record of the session");
            return KlarnaStatusMapper.Pending(KlarnaStatusMapper.UnverifiableStatus);
        }

        try
        {
            var session = await _api.GetHppSessionAsync(gatewayOrderId, ct);
            if (session is null)
            {
                // Not declined: a purged session may have been paid, and a wrong decline loses a real payment.
                return KlarnaStatusMapper.Pending(KlarnaStatusMapper.NotFoundStatus);
            }

            if (KlarnaStatusMapper.MapOpenSession(session) is { } open)
            {
                return open;
            }

            if (string.IsNullOrWhiteSpace(session.OrderId))
            {
                return KlarnaStatusMapper.Pending(session.Status);
            }

            var order = await _api.GetOrderAsync(session.OrderId, ct);
            if (order is null)
            {
                return KlarnaStatusMapper.Pending(KlarnaStatusMapper.NotFoundStatus);
            }

            var status = KlarnaStatusMapper.MapOrder(order, expected, _settings.Market.CurrencyNumeric);
            if (status.RawStatus == KlarnaStatusMapper.MismatchStatus)
            {
                Logger.LogWarning("Klarna order does not match the payment it was created for; reported as declined");
            }

            return status;
        }
        catch (Exception ex) when (ex is PluginHttpException or KlarnaApiException)
        {
            // Klarna could not be reached or answered something unreadable: not paid, the host asks again later.
            Logger.LogWarning("Klarna payment status could not be read: {Reason}", ex.Message);
            return KlarnaStatusMapper.Pending(KlarnaStatusMapper.UnreachableStatus);
        }
    }

    /// <inheritdoc />
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.GatewayOrderId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instruction.AmountMinor);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);
        if (string.IsNullOrWhiteSpace(instruction.RefundId) || instruction.RefundId.Length > MaxRefundIdLength
            || !instruction.RefundId.All(c => c is >= '!' and <= '~'))
        {
            throw new ArgumentException("The refund id must be 1 to 64 printable ASCII characters.", nameof(instruction));
        }

        EnsureMarketCurrency(instruction.Currency, nameof(instruction));

        var orderId = instruction.TransactionId ?? await ResolveOrderIdAsync(instruction.GatewayOrderId, ct);
        var order = await _api.GetOrderAsync(orderId, ct)
            ?? throw new InvalidOperationException("Klarna does not know the order to refund.");
        await EnsureOrderBelongsToPaymentAsync(order, instruction.GatewayOrderId, ct);

        // A retry of a refund that already went through answers the earlier refund instead of refunding again.
        if (FindRefund(order, instruction.RefundId) is { } earlier)
        {
            return earlier;
        }

        if (instruction.AmountMinor > order.CapturedAmount - order.RefundedAmount)
        {
            throw new InvalidOperationException("The refund is larger than what is still refundable on the Klarna order.");
        }

        var body = new KlarnaRefundCreate { RefundedAmount = instruction.AmountMinor, Reference = instruction.RefundId };
        var refundId = await _api.CreateRefundAsync(orderId, body, instruction.RefundId, ct);
        if (!string.IsNullOrWhiteSpace(refundId))
        {
            return refundId;
        }

        // Klarna sent no Refund-Id header: find the refund by the reference it was created with.
        var after = await _api.GetOrderAsync(orderId, ct);
        return (after is null ? null : FindRefund(after, instruction.RefundId))
            ?? throw new InvalidOperationException("Klarna accepted the refund but reported no refund id.");
    }

    /// <inheritdoc />
    public async Task<PaymentCancelResult> CancelPaymentAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        var session = await _api.GetHppSessionAsync(gatewayOrderId, ct);
        if (session is null)
        {
            return new PaymentCancelResult(PaymentCancelOutcome.AlreadyCancelled, null);
        }

        var outcome = CancelOutcomeOf(session.Status);
        if (outcome is not null)
        {
            return new PaymentCancelResult(outcome.Value, null);
        }

        try
        {
            var disabled = await _api.DisableHppSessionAsync(gatewayOrderId, ct);
            return new PaymentCancelResult(disabled ? PaymentCancelOutcome.Cancelled : PaymentCancelOutcome.AlreadyCancelled, null);
        }
        catch (KlarnaApiException ex) when (!ex.IsTransient)
        {
            // The payer may have finished the page between the read and the disable: read again before failing.
            var after = await _api.GetHppSessionAsync(gatewayOrderId, ct);
            if (after is not null && CancelOutcomeOf(after.Status) is { } settled)
            {
                return new PaymentCancelResult(settled, null);
            }

            throw;
        }
    }

    /// <inheritdoc />
    public Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        return _callbacks.HandleAsync(call, ct);
    }

    /// <summary>Maps a session status to a cancel outcome that needs no disable call.</summary>
    /// <param name="status">The session status.</param>
    /// <returns>The outcome, or <see langword="null"/> while the session is still open.</returns>
    private static PaymentCancelOutcome? CancelOutcomeOf(string? status)
    {
        return status switch
        {
            KlarnaHppStatus.Completed => PaymentCancelOutcome.NotCancellable,
            KlarnaHppStatus.Disabled or KlarnaHppStatus.Cancelled or KlarnaHppStatus.Failed
                or KlarnaHppStatus.Error or KlarnaHppStatus.Timeout => PaymentCancelOutcome.AlreadyCancelled,
            _ => null,
        };
    }

    /// <summary>Finds the refund of an order created with a refund id.</summary>
    /// <param name="order">The order.</param>
    /// <param name="refundId">The host's refund id, sent as the refund reference.</param>
    /// <returns>Klarna's refund id, or <see langword="null"/> when there is no such refund.</returns>
    private static string? FindRefund(KlarnaOrder order, string refundId)
    {
        return order.Refunds?
            .FirstOrDefault(refund => string.Equals(refund.Reference, refundId, StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(refund.RefundId))?
            .RefundId;
    }

    /// <summary>Finds the Klarna order id of a paid session, for a host that did not keep the transaction id.</summary>
    /// <param name="hppSessionId">The Hosted Payment Page session id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order id.</returns>
    /// <exception cref="InvalidOperationException">The session has no order.</exception>
    private async Task<string> ResolveOrderIdAsync(string hppSessionId, CancellationToken ct)
    {
        var session = await _api.GetHppSessionAsync(hppSessionId, ct);
        return session?.OrderId is { Length: > 0 } orderId
            ? orderId
            : throw new InvalidOperationException("The Klarna session has no order to refund.");
    }

    /// <summary>
    /// Checks that the currency the host names, when it names one (host 3.19.0 and later), is the market currency: this
    /// plugin charges and refunds in no other, so an amount in another currency's minor units is never sent to Klarna.
    /// </summary>
    /// <param name="currencyNumeric">The ISO 4217 numeric code the host sent, or <see langword="null"/> from an older host.</param>
    /// <param name="parameterName">The parameter named in the failure.</param>
    /// <exception cref="ArgumentException">The currency is not the market currency.</exception>
    private void EnsureMarketCurrency(string? currencyNumeric, string parameterName)
    {
        if (currencyNumeric is not null && !AcceptsCurrency(currencyNumeric))
        {
            throw new ArgumentException("The currency is not the one this Klarna account charges.", parameterName);
        }
    }

    /// <summary>Checks that an order is the one created for the payment: its currency, and its reference when the record is kept.</summary>
    /// <param name="order">The order.</param>
    /// <param name="hppSessionId">The payment's session id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the check passed.</returns>
    /// <exception cref="InvalidOperationException">The order belongs to another payment or is in another currency.</exception>
    private async Task EnsureOrderBelongsToPaymentAsync(KlarnaOrder order, string hppSessionId, CancellationToken ct)
    {
        if (!string.Equals(order.PurchaseCurrency, _settings.Market.CurrencyAlpha, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The Klarna order is not in the currency of this account.");
        }

        var record = await _records.FindBySessionAsync(hppSessionId, ct);
        if (record is not null && !string.Equals(order.MerchantReference1, record.OrderNumber, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The Klarna order does not belong to this payment.");
        }
    }
}
