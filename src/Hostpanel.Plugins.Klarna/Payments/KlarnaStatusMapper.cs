using Hostpanel.Plugins.Klarna.Api.Wire;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;

namespace Hostpanel.Plugins.Klarna.Payments;

/// <summary>
/// Turns what Klarna reports into a <see cref="GatewayPaymentStatus"/>. It is deliberately one sided: a payment is
/// <see cref="GatewayPaymentState.Paid"/> only when the order Klarna holds matches the reference, amount and currency the
/// plugin asked for, is accepted by the fraud check and is captured in full. Anything unknown or unexpected is reported
/// as not paid.
/// </summary>
internal static class KlarnaStatusMapper
{
    /// <summary>The raw status of an order that does not match what the plugin asked for.</summary>
    public const string MismatchStatus = "MISMATCH";

    /// <summary>The raw status of a payment whose state could not be read.</summary>
    public const string UnreachableStatus = "UNREACHABLE";

    /// <summary>The raw status of a session the plugin has no record of, so nothing can be compared.</summary>
    public const string UnverifiableStatus = "UNVERIFIABLE";

    /// <summary>The raw status of a session or order Klarna does not know.</summary>
    public const string NotFoundStatus = "NOT_FOUND";

    /// <summary>
    /// Maps a session that is not completed. A completed session answers <see langword="null"/>: its order must be read
    /// and checked with <see cref="MapOrder"/> before anything is reported.
    /// </summary>
    /// <param name="session">The session Klarna answered.</param>
    /// <returns>The status, or <see langword="null"/> for a completed session.</returns>
    public static GatewayPaymentStatus? MapOpenSession(KlarnaHppSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        return session.Status switch
        {
            KlarnaHppStatus.Completed => null,
            KlarnaHppStatus.Cancelled or KlarnaHppStatus.Failed or KlarnaHppStatus.Disabled
                or KlarnaHppStatus.Error or KlarnaHppStatus.Timeout => Declined(session.Status),

            // Waiting, back, in progress, a manual check, and any status Klarna adds later: not paid, ask again later.
            _ => Pending(session.Status),
        };
    }

    /// <summary>Maps the order of a completed session after comparing it with what the plugin asked for.</summary>
    /// <param name="order">The order Klarna answered.</param>
    /// <param name="expected">The record of what the plugin asked for.</param>
    /// <param name="currencyNumeric">The ISO 4217 numeric code of the expected currency, reported with a paid status.</param>
    /// <returns>The status.</returns>
    public static GatewayPaymentStatus MapOrder(KlarnaOrder order, KlarnaPaymentRecord expected, string currencyNumeric)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentException.ThrowIfNullOrWhiteSpace(currencyNumeric);

        if (order.Status is KlarnaOrderStatus.Cancelled or KlarnaOrderStatus.Expired
            || order.FraudStatus == KlarnaOrderStatus.FraudRejected)
        {
            return Declined(order.Status);
        }

        var matches = string.Equals(order.MerchantReference1, expected.OrderNumber, StringComparison.Ordinal)
            && string.Equals(order.PurchaseCurrency, expected.CurrencyAlpha, StringComparison.OrdinalIgnoreCase)
            && order.OrderAmount == expected.AmountMinor;
        if (!matches)
        {
            // Klarna's redirects and callbacks are not signed: an order that is not the one asked for is never paid.
            return Declined(MismatchStatus);
        }

        if (order.FraudStatus != KlarnaOrderStatus.FraudAccepted)
        {
            return Pending(order.Status);
        }

        var captured = order.Status is KlarnaOrderStatus.Captured or KlarnaOrderStatus.PartCaptured or KlarnaOrderStatus.Closed;
        if (captured && order.CapturedAmount == expected.AmountMinor && !string.IsNullOrWhiteSpace(order.OrderId))
        {
            return new GatewayPaymentStatus(
                GatewayPaymentState.Paid,
                order.OrderId,
                order.Status,
                order.CapturedAmount,
                currencyNumeric);
        }

        if (order.Status == KlarnaOrderStatus.Closed && order.CapturedAmount == 0)
        {
            // Closed with nothing captured: the order ended without taking money.
            return Declined(order.Status);
        }

        return Pending(order.Status);
    }

    /// <summary>Builds a pending status.</summary>
    /// <param name="raw">The raw status.</param>
    /// <returns>The status.</returns>
    public static GatewayPaymentStatus Pending(string? raw)
    {
        return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, raw);
    }

    /// <summary>Builds a declined status.</summary>
    /// <param name="raw">The raw status.</param>
    /// <returns>The status.</returns>
    public static GatewayPaymentStatus Declined(string? raw)
    {
        return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, raw);
    }
}
