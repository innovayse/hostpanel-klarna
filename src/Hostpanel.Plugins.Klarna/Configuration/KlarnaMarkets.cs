namespace Hostpanel.Plugins.Klarna.Configuration;

/// <summary>
/// The purchase countries this plugin accepts, each with its one currency and region. A country that is not listed is
/// refused instead of guessed, so the plugin never sends Klarna a country and currency pair it does not support. The
/// list follows Klarna's published market list; see the README for its verification status.
/// </summary>
public static class KlarnaMarkets
{
    /// <summary>ISO 4217 numeric code of the euro.</summary>
    private const string EuroNumeric = "978";

    /// <summary>Every supported market, by upper case country code.</summary>
    private static readonly IReadOnlyDictionary<string, KlarnaMarket> ByCountry = new KlarnaMarket[]
    {
        new("AT", "EUR", EuroNumeric, KlarnaRegion.Europe),
        new("BE", "EUR", EuroNumeric, KlarnaRegion.Europe),
        new("CH", "CHF", "756", KlarnaRegion.Europe),
        new("CZ", "CZK", "203", KlarnaRegion.Europe),
        new("DE", "EUR", EuroNumeric, KlarnaRegion.Europe),
        new("DK", "DKK", "208", KlarnaRegion.Europe),
        new("ES", "EUR", EuroNumeric, KlarnaRegion.Europe),
        new("FI", "EUR", EuroNumeric, KlarnaRegion.Europe),
        new("FR", "EUR", EuroNumeric, KlarnaRegion.Europe),
        new("GB", "GBP", "826", KlarnaRegion.Europe),
        new("GR", "EUR", EuroNumeric, KlarnaRegion.Europe),
        new("HU", "HUF", "348", KlarnaRegion.Europe),
        new("IE", "EUR", EuroNumeric, KlarnaRegion.Europe),
        new("IT", "EUR", EuroNumeric, KlarnaRegion.Europe),
        new("NL", "EUR", EuroNumeric, KlarnaRegion.Europe),
        new("NO", "NOK", "578", KlarnaRegion.Europe),
        new("PL", "PLN", "985", KlarnaRegion.Europe),
        new("PT", "EUR", EuroNumeric, KlarnaRegion.Europe),
        new("RO", "RON", "946", KlarnaRegion.Europe),
        new("SE", "SEK", "752", KlarnaRegion.Europe),
        new("SK", "EUR", EuroNumeric, KlarnaRegion.Europe),
        new("US", "USD", "840", KlarnaRegion.NorthAmerica),
        new("CA", "CAD", "124", KlarnaRegion.NorthAmerica),
        new("MX", "MXN", "484", KlarnaRegion.NorthAmerica),
        new("AU", "AUD", "036", KlarnaRegion.Oceania),
        new("NZ", "NZD", "554", KlarnaRegion.Oceania),
    }.ToDictionary(market => market.Country, StringComparer.Ordinal);

    /// <summary>Finds the market of a purchase country.</summary>
    /// <param name="country">The ISO 3166-1 alpha-2 code, in any case.</param>
    /// <param name="market">The market, or <see langword="null"/> when the country is not supported.</param>
    /// <returns><see langword="true"/> when the country is a supported market.</returns>
    public static bool TryFind(string? country, out KlarnaMarket? market)
    {
        market = null;
        if (country is not { Length: 2 } || !country.All(char.IsAsciiLetter))
        {
            return false;
        }

        return ByCountry.TryGetValue(country.ToUpperInvariant(), out market);
    }
}
