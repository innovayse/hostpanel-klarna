using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Hostpanel.Plugins.Klarna.Configuration;

/// <summary>
/// The checked settings of one Klarna account. The credentials print as <c>***</c> (generated <c>PrintMembers</c>), so
/// the record can never put them in a log line by accident.
/// </summary>
/// <param name="Username">The API username (UID).</param>
/// <param name="Password">The API password.</param>
/// <param name="Environment">Playground or production.</param>
/// <param name="Market">The purchase country with its currency and region.</param>
public sealed partial record KlarnaSettings(
    [property: SecretMember] string Username,
    [property: SecretMember] string Password,
    KlarnaEnvironment Environment,
    KlarnaMarket Market)
{
    /// <summary>
    /// Reads and checks the settings through a reader of saved values. Every failure names the setting, never its value.
    /// </summary>
    /// <param name="read">Reads one setting by its key; answers <see langword="null"/> when it is not set.</param>
    /// <returns>The checked settings.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="read"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">A setting is missing or not valid.</exception>
    public static KlarnaSettings Read(Func<string, string?> read)
    {
        ArgumentNullException.ThrowIfNull(read);

        var username = Require(read, KlarnaSettingKeys.ApiUsername);
        var password = Require(read, KlarnaSettingKeys.ApiPassword);
        if (username.Contains(':', StringComparison.Ordinal))
        {
            // Basic authentication joins the two with a colon, so a colon in the username would change the credential.
            throw Invalid(KlarnaSettingKeys.ApiUsername);
        }

        var region = Require(read, KlarnaSettingKeys.Region) switch
        {
            KlarnaSettingKeys.RegionEurope => KlarnaRegion.Europe,
            KlarnaSettingKeys.RegionNorthAmerica => KlarnaRegion.NorthAmerica,
            KlarnaSettingKeys.RegionOceania => KlarnaRegion.Oceania,
            _ => throw Invalid(KlarnaSettingKeys.Region),
        };

        var environment = Require(read, KlarnaSettingKeys.Environment) switch
        {
            KlarnaSettingKeys.EnvironmentPlayground => KlarnaEnvironment.Playground,
            KlarnaSettingKeys.EnvironmentProduction => KlarnaEnvironment.Production,
            _ => throw Invalid(KlarnaSettingKeys.Environment),
        };

        if (!KlarnaMarkets.TryFind(Require(read, KlarnaSettingKeys.PurchaseCountry), out var market) || market is null)
        {
            throw Invalid(KlarnaSettingKeys.PurchaseCountry);
        }

        if (market.Region != region)
        {
            // Klarna credentials belong to one region: a country of another region would always be refused.
            throw new InvalidOperationException(
                $"The Klarna setting '{KlarnaSettingKeys.PurchaseCountry}' belongs to another region than '{KlarnaSettingKeys.Region}'.");
        }

        return new KlarnaSettings(username, password, environment, market);
    }

    /// <summary>Reads a setting that must have a value.</summary>
    /// <param name="read">The reader of saved values.</param>
    /// <param name="key">The setting key.</param>
    /// <returns>The value, trimmed.</returns>
    /// <exception cref="InvalidOperationException">The setting is missing or blank.</exception>
    private static string Require(Func<string, string?> read, string key)
    {
        var value = read(key);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"The Klarna setting '{key}' is required.");
        }

        return value.Trim();
    }

    /// <summary>Builds the failure for a setting whose value is not valid.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The exception to throw.</returns>
    private static InvalidOperationException Invalid(string key)
    {
        return new InvalidOperationException($"The Klarna setting '{key}' is not valid.");
    }
}
