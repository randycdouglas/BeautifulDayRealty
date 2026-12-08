using System.Text.RegularExpressions;

namespace BeautifulDay.Tests;

public partial class GuardTests
{
    private const string Handoff = "docs/beautiful-day-handoff";
    private const string Web = "src/BeautifulDay.Web";

    private static string R(string rel) => RepoRoot.Combine(rel.Split('/'));

    [Theory]
    [InlineData("BeautifulDayRealty_logo.webp", "wwwroot/images/BeautifulDayRealty_logo.webp")]
    [InlineData("agents.json", "Data/Seed/agents.json")]
    public void Copied_assets_match_the_handoff_byte_for_byte(string source, string target)
    {
        Assert.Equal(File.ReadAllBytes(R($"{Handoff}/{source}")), File.ReadAllBytes(R($"{Web}/{target}")));
    }

    [Fact]
    public void Schema_template_fixture_matches_the_handoff()
    {
        Assert.Equal(
            File.ReadAllBytes(R($"{Handoff}/brokerage.schema.template.json")),
            File.ReadAllBytes(R("tests/BeautifulDay.Tests/Fixtures/brokerage.schema.template.json")));
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "Fixtures", "brokerage.schema.template.json")));
    }

    private static SortedDictionary<string, string> RootTokens(string css)
    {
        var match = RootBlock().Match(css);
        Assert.True(match.Success, ":root block not found");
        var tokens = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (Match m in Declaration().Matches(match.Groups[1].Value))
        {
            tokens[m.Groups[1].Value] = Regex.Replace(m.Groups[2].Value.Trim(), @"\s+", " ");
        }
        return tokens;
    }

    [Fact]
    public void Site_css_root_tokens_equal_the_handoff()
    {
        var source = RootTokens(File.ReadAllText(R($"{Handoff}/beautiful-day.css")));
        var copy = RootTokens(File.ReadAllText(R($"{Web}/wwwroot/css/site.css")));
        Assert.NotEmpty(source);
        Assert.Equal(source, copy);
    }

    [Fact]
    public void Site_css_has_no_absolute_urls()
    {
        var css = File.ReadAllText(R($"{Web}/wwwroot/css/site.css"));
        Assert.DoesNotContain("http:", css);
        Assert.DoesNotContain("https:", css);
    }

    [Fact]
    public void Site_css_only_differs_from_the_handoff_as_allowed()
    {
        var source = File.ReadAllText(R($"{Handoff}/beautiful-day.css"));
        var copy = File.ReadAllText(R($"{Web}/wwwroot/css/site.css"));
        var normalized = copy
            .Replace("\nhtml { font-synthesis-weight: none; }", "")
            .Replace("font-weight: 300 700;", "font-weight: 400 700;")
            .Replace("font-weight: 100 1000;", "font-weight: 400 700;");
        Assert.Equal(source.ReplaceLineEndings(), normalized.ReplaceLineEndings());
        Assert.Contains("html { font-synthesis-weight: none; }", copy);
    }

    [Fact]
    public void Components_have_no_rendermode_and_no_script_src()
    {
        var files = Directory.EnumerateFiles(R($"{Web}/Components"), "*.razor", SearchOption.AllDirectories).ToList();
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("@rendermode", text);
            Assert.DoesNotContain("<script src", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("blazor.web.js", text);
        }
    }

    [Fact]
    public void Fonts_exist_are_woff2_and_within_budget()
    {
        var dir = R($"{Web}/wwwroot/fonts");
        long total = 0;
        foreach (var name in new[] { "cormorant-garamond.woff2", "dm-sans.woff2" })
        {
            var path = Path.Combine(dir, name);
            Assert.True(File.Exists(path), name);
            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.Length > 4);
            Assert.Equal("wOF2", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
            total += bytes.Length;
        }
        Assert.True(total <= 160 * 1024, $"Fonts total {total} bytes");
        Assert.True(File.Exists(Path.Combine(dir, "OFL-CormorantGaramond.txt")));
        Assert.True(File.Exists(Path.Combine(dir, "OFL-DMSans.txt")));
    }

    [Fact]
    public void No_project_references_ListingSearch()
    {
        var files = Directory.EnumerateFiles(RepoRoot.Path, "*.*proj", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(RepoRoot.Path, "*.slnx", SearchOption.AllDirectories))
            .Concat(Directory.EnumerateFiles(RepoRoot.Path, "Directory.*.props", SearchOption.AllDirectories))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .ToList();
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            Assert.DoesNotContain("ListingSearch.", File.ReadAllText(file));
        }
    }

    [Fact]
    public void Search_url_contract_is_present_at_version_1()
    {
        var path = R("docs/contracts/SEARCH_URL_CONTRACT.md");
        Assert.True(File.Exists(path));
        Assert.Contains("Contract version: 1", File.ReadAllText(path));
    }

    [GeneratedRegex(@":root\s*\{([^}]*)\}")]
    private static partial Regex RootBlock();

    [GeneratedRegex(@"(--[\w-]+)\s*:\s*([^;]+);")]
    private static partial Regex Declaration();
}
