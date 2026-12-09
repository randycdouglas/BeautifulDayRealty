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

    // The S12 file (before the S12b quick links block) and the file as it is now (S12 plus the one owner-approved block).
    private const int S12Length = 20317;
    private const string S12Sha256 = "e475cdd0145e97338ce2a62c3a0cc81fd228b0b67d0ff06944674c56ef61d80e";
    private const int S12bLength = 22652;
    private const string S12bSha256 = "f4185fc840707a35098b74d290a8669f9db6f121894f77cb797e98c653a6acf7";
    private const string BlockBegin = "/* Quick links (S12b): begin.";
    private const string BlockEnd = "/* Quick links (S12b): end. */";

    private static string SiteCssPath => RepoRoot.Combine("src", "BeautifulDay.Web", "wwwroot", "css", "site.css");

    private static string Sha(byte[] bytes) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();

    /// <summary>Splits site.css into the text before the block, the block (begin line through end line, line ending included) and the rest.</summary>
    private static (string Before, string Block, string After) SplitQuickLinksBlock()
    {
        var text = File.ReadAllText(SiteCssPath, System.Text.Encoding.UTF8);
        var begin = text.IndexOf(BlockBegin, StringComparison.Ordinal);
        Assert.True(begin >= 0 && text.IndexOf(BlockBegin, begin + 1, StringComparison.Ordinal) < 0, "exactly one begin comment line");
        Assert.True(begin == 0 || text[begin - 1] == '\n', "the begin comment starts a line");
        var endStart = text.IndexOf(BlockEnd, begin, StringComparison.Ordinal);
        Assert.True(endStart > begin, "the end comment follows the begin comment");
        var endLine = text.IndexOf('\n', endStart);
        var end = endLine < 0 ? text.Length : endLine + 1;
        return (text[..begin], text[begin..end], text[end..]);
    }

    [Fact]
    public async Task Site_css_is_frozen()
    {
        var bytes = File.ReadAllBytes(SiteCssPath);
        Assert.Equal(S12bLength, bytes.Length);
        Assert.Equal(S12bSha256, Sha(bytes));
        await Task.CompletedTask;
    }

    [Fact]
    public void Site_css_without_the_quick_links_block_is_the_S12_file()
    {
        var (before, _, after) = SplitQuickLinksBlock();
        var bytes = new System.Text.UTF8Encoding(false).GetBytes(before + after);
        Assert.Equal(S12Length, bytes.Length);
        Assert.Equal(S12Sha256, Sha(bytes));
    }

    [Fact]
    public void Every_selector_in_the_quick_links_block_starts_with_quick_link()
    {
        var (_, block, _) = SplitQuickLinksBlock();
        var css = Regex.Replace(block, @"/\*.*?\*/", "", RegexOptions.Singleline);
        var selectors = new List<string>();
        foreach (Match rule in Regex.Matches(css, @"([^{}]+)\{"))
        {
            var prelude = rule.Groups[1].Value.Trim();
            if (prelude.StartsWith('@')) continue; // @media: its inner rules are matched on their own
            selectors.AddRange(prelude.Split(',').Select(s => s.Trim()));
        }
        Assert.NotEmpty(selectors);
        Assert.All(selectors, s => Assert.StartsWith(".quick-link", s));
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
