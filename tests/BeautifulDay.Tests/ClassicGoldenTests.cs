using System.Text.RegularExpressions;
using BeautifulDay.Web.Seo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

/// <summary>Makes rendered HTML comparable across runs: whitespace, per-request tokens, asset fingerprints and media names are replaced by fixed placeholders.</summary>
public static partial class HtmlNormalizer
{
    public static string Normalize(string html)
    {
        var s = html.Replace("\r\n", "\n");
        s = HiddenValue().Replace(s, m => m.Groups[1].Value + "TOKEN\"");
        s = Fingerprint().Replace(s, ".FP.$1");
        s = MediaName().Replace(s, "/media/MEDIA");
        s = Regex.Replace(s, @"\s+", " ");
        s = s.Replace(" />", ">").Replace("/>", ">"); // void-element serialization (dynamic vs static attributes) is not a difference
        s = Regex.Replace(s, @">\s+<", "><");
        return s.Trim();
    }

    // <input type="hidden" ... value="long token"> in either attribute order.
    [GeneratedRegex("(<input[^>]*?type=\"hidden\"[^>]*?value=\")[^\"]{24,}\"")]
    private static partial Regex HiddenValue();

    [GeneratedRegex(@"\.[A-Za-z0-9_-]{10}\.(css|woff2|webp|png|jpg|ico)")]
    private static partial Regex Fingerprint();

    [GeneratedRegex(@"/media/[0-9a-f]{32}(?:[-_.][A-Za-z0-9._-]*)?")]
    private static partial Regex MediaName();

    /// <summary>The same file name rule the capture harness uses: "/" is "home", slashes become underscores.</summary>
    public static string FileName(string route) => route == "/" ? "home" : route.Trim('/').Replace('/', '_');
}

/// <summary>
/// S12 section 10.1: the rendered Classic HTML of every public route, with everything published, equals the committed fixtures.
/// <c>BDR_UPDATE_GOLDEN=1</c> rewrites them (only from untouched Classic code).
/// </summary>
public class ClassicGoldenTests(FullSiteFactory factory) : IClassFixture<FullSiteFactory>
{
    public static async Task<List<string>> RoutesAsync(FullSiteFactory factory)
    {
        await factory.PrepareAsync();
        var services = factory.Services;
        var entries = await SiteMap.BuildAsync(services.GetRequiredService<IConfiguration>()["Site:CanonicalOrigin"], services.GetRequiredService<Web.Data.SiteContent>(), services.GetRequiredService<Web.Common.ILiveRoutes>());
        var routes = entries.Select(e => e.Path).ToList();
        foreach (var extra in new[] { "/thanks/contact", "/does-not-exist" }) if (!routes.Contains(extra)) routes.Add(extra);
        return routes;
    }

    private static string FixtureDir => RepoRoot.Combine("tests", "BeautifulDay.Tests", "Fixtures", "classic-golden");

    [Fact]
    public async Task Site_css_is_frozen()
    {
        var bytes = File.ReadAllBytes(RepoRoot.Combine("src", "BeautifulDay.Web", "wwwroot", "css", "site.css"));
        Assert.Equal(20317, bytes.Length);
        Assert.Equal("e475cdd0145e97338ce2a62c3a0cc81fd228b0b67d0ff06944674c56ef61d80e", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant());
        await Task.CompletedTask;
    }

    [Fact]
    public async Task Every_public_route_renders_the_golden_classic_html()
    {
        var update = Environment.GetEnvironmentVariable("BDR_UPDATE_GOLDEN") == "1";
        Directory.CreateDirectory(FixtureDir);
        var client = factory.CreateSiteClient();
        var failures = new List<string>();
        foreach (var route in await RoutesAsync(factory))
        {
            var html = HtmlNormalizer.Normalize(await (await client.GetAsync(route)).Content.ReadAsStringAsync());
            var file = Path.Combine(FixtureDir, HtmlNormalizer.FileName(route) + ".html");
            if (update) { File.WriteAllText(file, html); continue; }
            if (!File.Exists(file)) { failures.Add(route + ": no fixture"); continue; }
            var expected = HtmlNormalizer.Normalize(File.ReadAllText(file));
            if (expected != html)
            {
                var i = 0;
                while (i < Math.Min(expected.Length, html.Length) && expected[i] == html[i]) i++;
                failures.Add($"{route}: differs at {i}: expected …{expected.Substring(Math.Max(0, i - 40), Math.Min(120, expected.Length - Math.Max(0, i - 40)))}… got …{html.Substring(Math.Max(0, i - 40), Math.Min(120, html.Length - Math.Max(0, i - 40)))}…");
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
}
