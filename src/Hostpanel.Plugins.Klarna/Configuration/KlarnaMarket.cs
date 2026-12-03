namespace Hostpanel.Plugins.Klarna.Configuration;

/// <summary>One Klarna purchase country with the currency Klarna charges in there and the region that serves it.</summary>
/// <param name="Country">The ISO 3166-1 alpha-2 country code, upper case.</param>
/// <param name="CurrencyAlpha">The ISO 4217 three letter currency code, upper case.</param>
/// <param name="CurrencyNumeric">The ISO 4217 numeric currency code, the form <c>IPaymentPlugin.CurrencyCode</c> uses.</param>
/// <param name="Region">The Klarna region whose API serves the country.</param>
public sealed record KlarnaMarket(string Country, string CurrencyAlpha, string CurrencyNumeric, KlarnaRegion Region);
