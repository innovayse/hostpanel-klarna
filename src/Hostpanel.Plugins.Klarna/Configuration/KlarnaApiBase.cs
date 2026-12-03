namespace Hostpanel.Plugins.Klarna.Configuration;

/// <summary>
/// The Klarna API base address of each region and environment, as Klarna publishes them
/// (https://docs.klarna.com/api/api-urls/). Credentials are sent only to the address chosen here.
/// </summary>
public static class KlarnaApiBase
{
    /// <summary>Gets the base address for a region and environment.</summary>
    /// <param name="region">The account's region.</param>
    /// <param name="environment">Playground or production.</param>
    /// <returns>The absolute <c>https</c> base address, with a trailing slash.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The region or the environment is not a defined value.</exception>
    public static Uri For(KlarnaRegion region, KlarnaEnvironment environment)
    {
        var address = (region, environment) switch
        {
            (KlarnaRegion.Europe, KlarnaEnvironment.Production) => "https://api.klarna.com/",
            (KlarnaRegion.NorthAmerica, KlarnaEnvironment.Production) => "https://api-na.klarna.com/",
            (KlarnaRegion.Oceania, KlarnaEnvironment.Production) => "https://api-oc.klarna.com/",
            (KlarnaRegion.Europe, KlarnaEnvironment.Playground) => "https://api.playground.klarna.com/",
            (KlarnaRegion.NorthAmerica, KlarnaEnvironment.Playground) => "https://api-na.playground.klarna.com/",
            (KlarnaRegion.Oceania, KlarnaEnvironment.Playground) => "https://api-oc.playground.klarna.com/",
            _ => throw new ArgumentOutOfRangeException(nameof(region), "The Klarna region or environment is not known."),
        };

        return new Uri(address, UriKind.Absolute);
    }
}
