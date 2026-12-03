namespace Hostpanel.Plugins.Klarna.Configuration;

/// <summary>The setting keys declared in <c>plugin.json</c>, and their select values.</summary>
public static class KlarnaSettingKeys
{
    /// <summary>The plugin id, the middle segment of every configuration key and the name of the host's HTTP client.</summary>
    public const string PluginId = "klarna";

    /// <summary>The API username (UID).</summary>
    public const string ApiUsername = "apiUsername";

    /// <summary>The API password.</summary>
    public const string ApiPassword = "apiPassword";

    /// <summary>The region select.</summary>
    public const string Region = "region";

    /// <summary>The environment select.</summary>
    public const string Environment = "environment";

    /// <summary>The purchase country.</summary>
    public const string PurchaseCountry = "purchaseCountry";

    /// <summary>The region value for Europe.</summary>
    public const string RegionEurope = "eu";

    /// <summary>The region value for North America.</summary>
    public const string RegionNorthAmerica = "na";

    /// <summary>The region value for Oceania.</summary>
    public const string RegionOceania = "oc";

    /// <summary>The environment value for the playground.</summary>
    public const string EnvironmentPlayground = "playground";

    /// <summary>The environment value for production.</summary>
    public const string EnvironmentProduction = "production";
}
