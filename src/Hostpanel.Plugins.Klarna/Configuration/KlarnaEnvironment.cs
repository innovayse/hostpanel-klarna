namespace Hostpanel.Plugins.Klarna.Configuration;

/// <summary>Whether the plugin talks to the Klarna test environment or to production.</summary>
public enum KlarnaEnvironment
{
    /// <summary>The playground (test) environment; no money moves.</summary>
    Playground = 1,

    /// <summary>The production environment.</summary>
    Production = 2,
}
