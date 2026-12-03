using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Hostpanel.Plugins.Klarna.Tests.Support;

namespace Hostpanel.Plugins.Klarna.Tests;

/// <summary>
/// The Klarna logo is the official one, unaltered, wherever the repository shows it.
/// </summary>
public sealed class BrandAssetsTests
{
    /// <summary>
    /// The SHA-256 of the logo's paths, each written as its fill, a bar, its path data and a line feed, in the order
    /// the official file lists them. It pins the path data and the colors of the file the logo was taken from, so a
    /// redrawn or recolored logo fails.
    /// </summary>
    private const string OfficialLogoDigest = "0dac04e7f06cbfa03faa068338dfb1a345de231c32888c86410899327100af88";

    /// <summary>
    /// The number of paths of the official logo.
    /// </summary>
    private const int OfficialPathCount = 2;

    /// <summary>
    /// The view box of the official logo.
    /// </summary>
    private const string OfficialViewBox = "0 0 1448 609";

    /// <summary>
    /// The design sources that show the logo.
    /// </summary>
    private static readonly string[] DesignSources =
    [
        "klarna-cover.svg",
        "klarna-1-hero.svg",
        "klarna-3-checkout.svg",
    ];

    /// <summary>
    /// Reads the paths of an SVG file that carry the logo: every path with a fill.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>The fill and path data of each path, in order.</returns>
    private static List<(string Fill, string Data)> LogoPaths(string path)
    {
        // XDocument.Load refuses a DTD by default, so the file cannot pull in anything external.
        return XDocument.Load(path).Descendants()
            .Where(element => element.Name.LocalName == "path" && element.Attribute("fill") is not null)
            .Select(element => (element.Attribute("fill")!.Value, element.Attribute("d")?.Value ?? string.Empty))
            .ToList();
    }

    /// <summary>
    /// Hashes the logo paths the way <see cref="OfficialLogoDigest"/> was made.
    /// </summary>
    /// <param name="paths">The paths.</param>
    /// <returns>The lower case hexadecimal digest.</returns>
    private static string Digest(IEnumerable<(string Fill, string Data)> paths)
    {
        var text = string.Concat(paths.Select(p => p.Fill + "|" + p.Data + "\n"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }

    /// <summary>
    /// The icon is the official logo with only a role added to its root.
    /// </summary>
    [Fact]
    public void Icon_TheFile_IsTheOfficialLogoWithOnlyARoleAdded()
    {
        var iconPath = RepositoryFiles.ProjectPath("assets", "icon.svg");
        var root = XDocument.Load(iconPath).Root ?? throw new InvalidOperationException("The icon has no root.");

        Assert.Equal(
            new[] { "fill=none", "height=18.93", "role=img", "viewBox=" + OfficialViewBox, "width=44.98", "xmlns=http://www.w3.org/2000/svg" },
            root.Attributes().Select(attribute => $"{attribute.Name.LocalName}={attribute.Value}").Order().ToArray());
        Assert.Equal(
            Enumerable.Repeat("path", OfficialPathCount).Prepend("title").ToArray(),
            root.Elements().Select(element => element.Name.LocalName).ToArray());
        var paths = LogoPaths(iconPath);
        Assert.Equal(OfficialPathCount, paths.Count);
        Assert.Equal(OfficialLogoDigest, Digest(paths));
    }

    /// <summary>
    /// Every design source carries the official path data unchanged.
    /// </summary>
    [Fact]
    public void DesignSources_TheLogo_IsTheOfficialPathDataUnchanged()
    {
        foreach (var name in DesignSources)
        {
            Assert.Equal(OfficialLogoDigest, Digest(LogoPaths(RepositoryFiles.Path("design", name))));
        }
    }

    /// <summary>
    /// The readme names where the logo came from.
    /// </summary>
    [Fact]
    public void Readme_TheBrandSection_NamesTheSourceOfTheLogo()
    {
        var readme = File.ReadAllText(RepositoryFiles.Path("README.md"));

        Assert.Contains(
            "https://x.klarnacdn.net/payment-method/assets/badges/generic/klarna.svg",
            readme,
            StringComparison.Ordinal);
    }
}
