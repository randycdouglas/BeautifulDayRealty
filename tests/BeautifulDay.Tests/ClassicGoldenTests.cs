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

    // The S12 file (before the S12b quick links block) and the file as it is now (S12 plus the owner-approved marked blocks: quick links S12b, team portraits S12d, photo frames S12e, community grid S13, footer logo S15b).
    private const int S12Length = 20317;
    private const string S12Sha256 = "e475cdd0145e97338ce2a62c3a0cc81fd228b0b67d0ff06944674c56ef61d80e";
    private const int CurrentLength = 25367;
    private const string CurrentSha256 = "1aaaa5553a7616ce1d3b4b1075b3d1a1384773b6bf9037c38ae8e4a8d06793eb";

    /// <summary>Every marked block added to site.css since the S12 freeze: begin text, end text. Removing all of them must give back the S12 file.</summary>
    private static readonly (string Begin, string End)[] MarkedBlocks = [("/* Quick links (S12b): begin.", "/* Quick links (S12b): end. */"), ("/* Team portraits (S12d): begin.", "/* Team portraits (S12d): end. */"), ("/* Photo frames (S12e): begin.", "/* Photo frames (S12e): end. */"), ("/* Community grid (S13): begin.", "/* Community grid (S13): end. */"), ("/* Footer logo (S15b): begin.", "/* Footer logo (S15b): end. */")];
    private const string HomeHeroSelector = ".hero--home:has(+ .quick-links)";

    private static string SiteCssPath => RepoRoot.Combine("src", "BeautifulDay.Web", "wwwroot", "css", "site.css");

    private static string Sha(byte[] bytes) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();

    /// <summary>Removes one marked block (begin line through end line, line ending included) and returns the text without it and the block.</summary>
    private static (string Without, string Block) RemoveBlock(string text, string blockBegin, string blockEnd)
    {
        var begin = text.IndexOf(blockBegin, StringComparison.Ordinal);
        Assert.True(begin >= 0 && text.IndexOf(blockBegin, begin + 1, StringComparison.Ordinal) < 0, "exactly one begin comment line");
        Assert.True(begin == 0 || text[begin - 1] == '\n', "the begin comment starts a line");
        var endStart = text.IndexOf(blockEnd, begin, StringComparison.Ordinal);
        Assert.True(endStart > begin, "the end comment follows the begin comment");
        var endLine = text.IndexOf('\n', endStart);
        var end = endLine < 0 ? text.Length : endLine + 1;
        return (text[..begin] + text[end..], text[begin..end]);
    }

    private static string BlockText(int index) => RemoveBlock(File.ReadAllText(SiteCssPath, System.Text.Encoding.UTF8), MarkedBlocks[index].Begin, MarkedBlocks[index].End).Block;

    private static string QuickLinksBlock() => BlockText(0);

    [Fact]
    public async Task Site_css_is_frozen()
    {
        var bytes = File.ReadAllBytes(SiteCssPath);
        Assert.Equal(CurrentLength, bytes.Length);
        Assert.Equal(CurrentSha256, Sha(bytes));
        await Task.CompletedTask;
    }

    [Fact]
    public void Site_css_without_the_quick_links_block_is_the_S12_file()
    {
        var text = File.ReadAllText(SiteCssPath, System.Text.Encoding.UTF8);
        foreach (var (begin, end) in MarkedBlocks) text = RemoveBlock(text, begin, end).Without;
        var bytes = new System.Text.UTF8Encoding(false).GetBytes(text);
        Assert.Equal(S12Length, bytes.Length);
        Assert.Equal(S12Sha256, Sha(bytes));
    }

    /// <summary>Each rule of the block as (the @media query it sits in or null, selector list, declarations).</summary>
    private static List<(string? Media, string Selector, string Declarations)> BlockRules()
    {
        var css = Regex.Replace(QuickLinksBlock(), @"/\*.*?\*/", "", RegexOptions.Singleline);
        var rules = new List<(string?, string, string)>();
        string? media = null;
        var i = 0;
        while (i < css.Length)
        {
            var open = css.IndexOf('{', i);
            if (open < 0) break;
            var prelude = css[i..open].Trim();
            if (prelude.StartsWith("@media", StringComparison.Ordinal))
            {
                // either a group (rules follow, closed by a lone brace) or a one-line @media with its rule inside
                var close = css.IndexOf('}', open);
                var nextOpen = css.IndexOf('{', open + 1);
                media = prelude["@media".Length..].Trim();
                if (nextOpen >= 0 && nextOpen < close) { i = open + 1; continue; }
                i = close + 1; media = null; continue;
            }
            var end = css.IndexOf('}', open);
            rules.Add((media, prelude, css[(open + 1)..end].Trim()));
            i = end + 1;
            var rest = css[i..].TrimStart();
            if (media is not null && rest.StartsWith('}')) { media = null; i = css.Length - rest.Length + 1; }
        }
        return rules;
    }

    [Fact]
    public void Every_selector_in_the_quick_links_block_starts_with_quick_link_or_is_the_home_hero_next_to_the_quick_links()
    {
        var css = Regex.Replace(QuickLinksBlock(), @"/\*.*?\*/", "", RegexOptions.Singleline);
        var selectors = new List<string>();
        foreach (Match rule in Regex.Matches(css, @"([^{}]+)\{"))
        {
            var prelude = rule.Groups[1].Value.Trim();
            if (prelude.StartsWith('@')) continue; // @media: its inner rules are matched on their own
            selectors.AddRange(prelude.Split(',').Select(s => s.Trim()));
        }
        Assert.NotEmpty(selectors);
        Assert.All(selectors, s => Assert.True(s.StartsWith(".quick-link", StringComparison.Ordinal) || s == HomeHeroSelector || s.StartsWith(HomeHeroSelector + " .hero__text", StringComparison.Ordinal), s));
    }

    [Fact]
    public void Every_selector_in_the_community_grid_block_starts_with_tile()
    {
        var css = Regex.Replace(BlockText(3), @"/\*.*?\*/", "", RegexOptions.Singleline);
        var selectors = new List<string>();
        foreach (Match rule in Regex.Matches(css, @"([^{}]+)\{"))
        {
            var prelude = rule.Groups[1].Value.Trim();
            if (prelude.StartsWith('@')) continue; // @media: its inner rules are matched on their own
            selectors.AddRange(prelude.Split(',').Select(s => s.Trim()));
        }
        Assert.NotEmpty(selectors);
        Assert.All(selectors, s => Assert.True(s.StartsWith(".tile", StringComparison.Ordinal), s));
    }

    [Fact]
    public void The_home_hero_rules_in_the_block_are_screen_only_and_change_only_bottom_room()
    {
        var hero = BlockRules().Where(r => r.Selector.StartsWith(".hero--home", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(hero);
        foreach (var (media, selector, declarations) in hero)
        {
            Assert.True(media is not null && media.StartsWith("screen", StringComparison.Ordinal), selector + " must sit inside @media screen");
            var props = declarations.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(d => d.Split(':')[0].Trim()).ToList();
            Assert.All(props, p => Assert.Contains(p, new[] { "min-height", "margin-bottom", "padding-bottom" }));
        }
    }

    [Fact]
    public void Only_the_home_fixture_contains_the_quick_links()
    {
        var withLinks = Directory.GetFiles(FixtureDir, "*.html").Where(f => File.ReadAllText(f).Contains("class=\"quick-links\"", StringComparison.Ordinal)).Select(Path.GetFileName).ToList();
        Assert.Equal(["home.html"], withLinks);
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
