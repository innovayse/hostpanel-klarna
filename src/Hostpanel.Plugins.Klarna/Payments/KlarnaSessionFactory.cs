using Hostpanel.Plugins.Klarna.Api;
using Hostpanel.Plugins.Klarna.Api.Wire;
using Hostpanel.Plugins.Klarna.Configuration;
using Hostpanel.Sdk.Plugins.Payment;

namespace Hostpanel.Plugins.Klarna.Payments;

/// <summary>
/// Checks a <see cref="PaymentInstruction"/> and builds the Klarna Payments and Hosted Payment Page sessions for it. The
/// invoice is sent as one digital line whose total is the amount, because Klarna requires the lines to add up to the
/// order amount in whole quantities, which fractional invoice quantities cannot promise. No payer data is sent.
/// </summary>
internal static class KlarnaSessionFactory
{
    /// <summary>The route of the status callback, as declared under <c>api.callbacks</c> in <c>plugin.json</c>.</summary>
    public const string StatusCallbackRoute = "/status";

    /// <summary>The query parameter of the callback address that carries the hashed order number.</summary>
    public const string OrderQueryName = "order";

    /// <summary>The query parameter of the callback address that carries the one-time token.</summary>
    public const string TokenQueryName = "token";

    /// <summary>The largest line and order amount Klarna accepts (<c>order_line.total_amount</c> maximum).</summary>
    public const long MaxAmountMinor = 100_000_000;

    /// <summary>The longest reference or name Klarna accepts.</summary>
    private const int MaxTextLength = 255;

    /// <summary>The order line type of a service invoice.</summary>
    private const string DigitalLineType = "digital";

    /// <summary>The session intent of a one-off purchase.</summary>
    private const string BuyIntent = "buy";

    /// <summary>The place order mode in which the page places and captures the order itself.</summary>
    private const string CaptureOrderMode = "CAPTURE_ORDER";

    /// <summary>The language of the payment page when the host names none or an invalid one.</summary>
    private const string DefaultLanguage = "en";

    /// <summary>Checks the parts of an instruction the plugin relies on.</summary>
    /// <param name="instruction">The instruction.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The order number or the return address is not valid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not positive or above Klarna's limit.</exception>
    public static void Validate(PaymentInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        if (string.IsNullOrWhiteSpace(instruction.OrderNumber) || instruction.OrderNumber.Length > MaxTextLength
            || instruction.OrderNumber.Any(char.IsControl))
        {
            throw new ArgumentException("The order number is empty, too long or holds a control character.", nameof(instruction));
        }

        if (instruction.AmountMinor is <= 0 or > MaxAmountMinor)
        {
            throw new ArgumentOutOfRangeException(nameof(instruction), "The amount must be positive and within Klarna's limit.");
        }

        if (!KlarnaAddress.IsHttps(instruction.ReturnUrl))
        {
            throw new ArgumentException("The return address must be an absolute https address.", nameof(instruction));
        }
    }

    /// <summary>Builds the Klarna Payments session of an instruction.</summary>
    /// <param name="instruction">The checked instruction.</param>
    /// <param name="market">The account's market.</param>
    /// <returns>The session body.</returns>
    public static KlarnaPaymentSessionCreate PaymentSession(PaymentInstruction instruction, KlarnaMarket market)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(market);

        var line = new KlarnaOrderLine
        {
            Type = DigitalLineType,
            Reference = instruction.OrderNumber,
            Name = LineName(instruction.OrderNumber),
            Quantity = 1,
            UnitPrice = instruction.AmountMinor,
            TaxRate = 0,
            TotalAmount = instruction.AmountMinor,
            TotalTaxAmount = 0,
        };

        return new KlarnaPaymentSessionCreate
        {
            PurchaseCountry = market.Country,
            PurchaseCurrency = market.CurrencyAlpha,
            Locale = Locale(instruction.Language, market.Country),
            OrderAmount = instruction.AmountMinor,
            OrderTaxAmount = 0,
            OrderLines = [line],
            MerchantReference1 = instruction.OrderNumber,
            Intent = BuyIntent,
        };
    }

    /// <summary>Builds the Hosted Payment Page session that pays a Klarna Payments session.</summary>
    /// <param name="paymentSessionAddress">The absolute address of the Klarna Payments session.</param>
    /// <param name="returnUrl">The host's return address; every payer outcome lands there and the host reads the status.</param>
    /// <param name="statusCallbackAddress">The status callback address, or <see langword="null"/> for none.</param>
    /// <returns>The session body.</returns>
    public static KlarnaHppSessionCreate HostedPage(string paymentSessionAddress, string returnUrl, string? statusCallbackAddress)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(paymentSessionAddress);
        ArgumentException.ThrowIfNullOrWhiteSpace(returnUrl);

        return new KlarnaHppSessionCreate
        {
            PaymentSessionUrl = paymentSessionAddress,
            MerchantUrls = new KlarnaHppMerchantUrls
            {
                Success = returnUrl,
                Cancel = returnUrl,
                Back = returnUrl,
                Failure = returnUrl,
                Error = returnUrl,
                StatusUpdate = statusCallbackAddress,
            },
            Options = new KlarnaHppOptions { PlaceOrderMode = CaptureOrderMode },
        };
    }

    /// <summary>
    /// Builds the status callback address under the host's callback base, or answers <see langword="null"/> when the host
    /// gave no usable https base: the host then still reads pending payments on its own schedule.
    /// </summary>
    /// <param name="callbackBaseUrl">The host's callback base, with no trailing slash.</param>
    /// <param name="orderNumber">The host's order number.</param>
    /// <param name="token">The one-time token of the session.</param>
    /// <returns>The address, or <see langword="null"/>.</returns>
    public static string? StatusCallbackAddress(string? callbackBaseUrl, string orderNumber, string token)
    {
        if (!KlarnaAddress.IsHttps(callbackBaseUrl) || callbackBaseUrl.Contains('?', StringComparison.Ordinal))
        {
            return null;
        }

        return string.Concat(
            callbackBaseUrl.TrimEnd('/'),
            StatusCallbackRoute,
            "?", OrderQueryName, "=", KlarnaHash.Of(orderNumber),
            "&", TokenQueryName, "=", Uri.EscapeDataString(token));
    }

    /// <summary>Builds the RFC 1766 locale of the payment page.</summary>
    /// <param name="language">The ISO 639-1 language the host asked for, or <see langword="null"/>.</param>
    /// <param name="country">The purchase country.</param>
    /// <returns>For example <c>sv-SE</c>, or <c>en-SE</c> when the language is missing or not two letters.</returns>
    private static string Locale(string? language, string country)
    {
        var code = language is { Length: 2 } && language.All(char.IsAsciiLetter) ? language.ToLowerInvariant() : DefaultLanguage;
        return code + "-" + country;
    }

    /// <summary>Builds the name of the single order line.</summary>
    /// <param name="orderNumber">The order number.</param>
    /// <returns>The name, within Klarna's length limit.</returns>
    private static string LineName(string orderNumber)
    {
        var name = "Invoice payment " + orderNumber;
        return name.Length <= MaxTextLength ? name : name[..MaxTextLength];
    }
}
