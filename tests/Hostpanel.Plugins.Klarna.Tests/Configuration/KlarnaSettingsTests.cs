using Hostpanel.Plugins.Klarna.Configuration;
using Hostpanel.Plugins.Klarna.Tests.Fixtures;
using Hostpanel.Sdk.Plugins.Store;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hostpanel.Plugins.Klarna.Tests.Configuration;

/// <summary>The settings are checked when the plugin is built, and the credentials never print.</summary>
public sealed class KlarnaSettingsTests
{
    /// <summary>A complete Swedish playground account reads as such.</summary>
    [Fact]
    public void Read_ValidSettings_ReadsTheMarket()
    {
        var configuration = KlarnaPluginHarness.Configuration();

        var settings = KlarnaSettings.Read(key => configuration["integration:klarna:" + key]);

        settings.Environment.Should().Be(KlarnaEnvironment.Playground);
        settings.Market.Country.Should().Be("SE");
        settings.Market.CurrencyAlpha.Should().Be("SEK");
        settings.Market.Region.Should().Be(KlarnaRegion.Europe);
    }

    /// <summary>The printed settings never show the credentials.</summary>
    [Fact]
    public void ToString_MasksTheCredentials()
    {
        var configuration = KlarnaPluginHarness.Configuration();

        var text = KlarnaSettings.Read(key => configuration["integration:klarna:" + key]).ToString();

        text.Should().NotContain(KlarnaPluginHarness.Password).And.NotContain(KlarnaPluginHarness.Username);
    }

    /// <summary>A missing or invalid setting stops the plugin from being built, and the failure never shows a value.</summary>
    /// <param name="key">The setting to change.</param>
    /// <param name="value">The value, or <see langword="null"/> to remove it.</param>
    [Theory]
    [InlineData("apiPassword", null)]
    [InlineData("apiUsername", " ")]
    [InlineData("apiUsername", "user:with-colon")]
    [InlineData("region", "asia")]
    [InlineData("environment", "staging")]
    [InlineData("purchaseCountry", "AM")]
    [InlineData("purchaseCountry", "US")]
    public void Constructor_InvalidSettings_Throws(string key, string? value)
    {
        var configuration = KlarnaPluginHarness.Configuration(new Dictionary<string, string?> { [key] = value });

        var act = () => new KlarnaPaymentPlugin(
            configuration,
            NullLogger<KlarnaPaymentPlugin>.Instance,
            new StubHttpClientFactory(),
            new InMemoryPluginStore());

        act.Should().Throw<InvalidOperationException>()
            .Which.Message.Should().NotContain(KlarnaPluginHarness.Password);
    }

    /// <summary>Every region and environment has a published https address.</summary>
    /// <param name="region">The region.</param>
    /// <param name="environment">The environment.</param>
    /// <param name="expected">The published address.</param>
    [Theory]
    [InlineData(KlarnaRegion.Europe, KlarnaEnvironment.Production, "https://api.klarna.com/")]
    [InlineData(KlarnaRegion.NorthAmerica, KlarnaEnvironment.Production, "https://api-na.klarna.com/")]
    [InlineData(KlarnaRegion.Oceania, KlarnaEnvironment.Production, "https://api-oc.klarna.com/")]
    [InlineData(KlarnaRegion.Europe, KlarnaEnvironment.Playground, "https://api.playground.klarna.com/")]
    [InlineData(KlarnaRegion.NorthAmerica, KlarnaEnvironment.Playground, "https://api-na.playground.klarna.com/")]
    [InlineData(KlarnaRegion.Oceania, KlarnaEnvironment.Playground, "https://api-oc.playground.klarna.com/")]
    public void ApiBase_IsThePublishedAddress(KlarnaRegion region, KlarnaEnvironment environment, string expected)
    {
        KlarnaApiBase.For(region, environment).AbsoluteUri.Should().Be(expected);
    }
}
