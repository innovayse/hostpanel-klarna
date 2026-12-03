namespace Hostpanel.Plugins.Klarna.Configuration;

/// <summary>The Klarna region an account belongs to; each region has its own API addresses and credentials.</summary>
public enum KlarnaRegion
{
    /// <summary>Europe (<c>api.klarna.com</c>).</summary>
    Europe = 1,

    /// <summary>North America (<c>api-na.klarna.com</c>).</summary>
    NorthAmerica = 2,

    /// <summary>Oceania (<c>api-oc.klarna.com</c>).</summary>
    Oceania = 3,
}
