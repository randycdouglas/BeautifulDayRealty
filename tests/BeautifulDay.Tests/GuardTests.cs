using System.Text.RegularExpressions;

namespace BeautifulDay.Tests;

public partial class GuardTests
{
    private const string Handoff = "docs/beautiful-day-handoff";
    private const string Web = "src/BeautifulDay.Web";

    private static string R(string rel) => RepoRoot.Combine(rel.Split('/'));

    [Theory]
    [InlineData("BeautifulDayRealty_logo.webp", "wwwroot/images/BeautifulDayRealty_logo.webp")]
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
    public void Site_css_reference_tokens_equal_the_v3_reference()
    {
        var source = RootTokens(File.ReadAllText(R("docs/BDR-v3/style.css")));
        var copy = RootTokens(File.ReadAllText(R($"{Web}/wwwroot/css/site.css")));
        foreach (var name in new[] { "--ink", "--ivory", "--linen", "--bronze", "--accent", "--serif", "--sans" })
        {
            Assert.True(source.ContainsKey(name), name);
            Assert.Equal(source[name], copy[name]);
        }
    }

    [Fact]
    public void Logo_equals_the_v3_reference_logo_and_no_svg_ships()
    {
        Assert.Equal(File.ReadAllBytes(R("docs/BDR-v3/assets/logo.webp")), File.ReadAllBytes(R($"{Web}/wwwroot/images/BeautifulDayRealty_logo.webp")));
        Assert.Empty(Directory.EnumerateFiles(R($"{Web}/wwwroot"), "*.svg", SearchOption.AllDirectories));
        var css = File.ReadAllText(R($"{Web}/wwwroot/css/site.css"));
        Assert.DoesNotContain(".svg", css);
        foreach (Match m in Regex.Matches(css, @"url\(([^)]*)\)")) Assert.Contains("/fonts/", m.Groups[1].Value);
    }

    [Fact]
    public void Site_css_has_no_absolute_urls()
    {
        var css = File.ReadAllText(R($"{Web}/wwwroot/css/site.css"));
        Assert.DoesNotContain("http:", css);
        Assert.DoesNotContain("https:", css);
    }

    private static readonly string[] NamedColours = ["white", "black", "red", "blue", "green", "gray", "grey", "silver", "gold", "transparent"];

    private static HashSet<string> ColourLiterals(string css)
    {
        css = RootBlock().Replace(css, "");
        css = Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline);
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in Regex.Matches(css, @"#[0-9a-fA-F]{3,8}\b|\b(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch|color-mix)\(")) found.Add(m.Value);
        foreach (Match m in Regex.Matches(css, @"(?<![-\w(])(" + string.Join("|", NamedColours) + @")(?![-\w)])", RegexOptions.IgnoreCase)) found.Add(m.Value);
        return found;
    }

    [Fact]
    public void Site_css_has_no_colour_literal_outside_root()
    {
        Assert.Empty(ColourLiterals(File.ReadAllText(R($"{Web}/wwwroot/css/site.css"))));
    }

    [Fact]
    public void Site_css_declares_font_family_only_in_the_three_font_faces()
    {
        var css = File.ReadAllText(R($"{Web}/wwwroot/css/site.css"));
        Assert.Equal(3, Regex.Matches(css, @"font-family\s*:(?!\s*var\()").Count);
        Assert.Equal(3, Regex.Matches(css, @"@font-face\s*\{\s*font-family\s*:").Count);
    }
    private static IEnumerable<string> RazorFiles() =>
        Directory.EnumerateFiles(R($"{Web}/Components"), "*.razor", SearchOption.AllDirectories);

    [Fact]
    public void Razor_files_contain_no_phone_shaped_literal()
    {
        var phone = new Regex(@"\(?\b\d{3}\)?[\s.\-]\d{3}[\s.\-]\d{4}\b");
        foreach (var file in RazorFiles())
        {
            Assert.False(phone.IsMatch(File.ReadAllText(file)), $"Phone-shaped literal in {file}");
        }
    }

    [Fact]
    public void Street_address_appears_in_no_razor_file()
    {
        foreach (var file in RazorFiles())
        {
            Assert.DoesNotContain("210 Edith", File.ReadAllText(file), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Razor_files_have_no_inline_style_attribute()
    {
        foreach (var file in RazorFiles())
        {
            Assert.DoesNotContain("style=", File.ReadAllText(file), StringComparison.OrdinalIgnoreCase);
        }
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
        foreach (var name in new[] { "cormorant-garamond.woff2", "cormorant-garamond-italic.woff2", "dm-sans.woff2" })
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

    [GeneratedRegex(@"(--[\w-]+)\s*:\s*([^;]+)(?:;|$)")]
    private static partial Regex Declaration();
}

public class HygieneGuardTests
{
    private static string Web(string rel) => RepoRoot.Combine("src", "BeautifulDay.Web", rel);

    private static IEnumerable<string> SettingsFiles() =>
        Directory.EnumerateFiles(RepoRoot.Combine("src"), "appsettings*.json", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));

    [Fact]
    public void No_tracked_settings_file_holds_a_credential_or_the_host_name()
    {
        var files = SettingsFiles().ToList();
        Assert.True(files.Count >= 3);
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("Password=", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("User Id=", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("databaseasp.net", text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Development_settings_name_localdb_and_production_settings_have_no_placeholder()
    {
        Assert.Contains("(localdb)", File.ReadAllText(Web("appsettings.json")), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("REPLACE", File.ReadAllText(Web("appsettings.Production.json")));
    }

    [Fact]
    public void Only_the_seeder_calls_migrate_and_it_refuses_outside_development()
    {
        var offenders = Directory.EnumerateFiles(RepoRoot.Combine("src"), "*.*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".cs") || f.EndsWith(".razor"))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => Regex.IsMatch(File.ReadAllText(f), @"\.Migrate(Async)?\("))
            .Select(Path.GetFileName)
            .ToList();
        Assert.Equal(["Seeder.cs"], offenders);
        var seeder = File.ReadAllText(Web("Data/Seeder.cs"));
        Assert.Matches(@"IsDevelopment\(\)\)\s*\{\s*throw[^;]*;\s*\}\s*await using var scope[\s\S]*MigrateAsync", seeder);
        var program = File.ReadAllText(Web("Program.cs"));
        Assert.Matches(@"if \(development\)\s*\{[^}]*MigrateAndSeedAsync", program);
    }

    [Fact]
    public void Projects_never_publish_app_data_or_the_local_settings_file()
    {
        var project = File.ReadAllText(Web("BeautifulDay.Web.csproj"));
        Assert.Contains("appsettings.Local.json\" CopyToPublishDirectory=\"Never\"", project);
        Assert.Contains("Content Remove=\"App_Data", project);
    }

    [Fact]
    public void Only_the_search_link_component_home_and_the_two_admin_editors_use_the_link_builder()
    {
        var allowed = new[] { "SearchLink.razor", "Home.razor", "SettingsEdit.razor", "CommunityEdit.razor" };
        var offenders = Directory.EnumerateFiles(RepoRoot.Combine("src"), "*.razor", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && File.ReadAllText(f).Contains("SearchLinkBuilder"))
            .Select(Path.GetFileName).Where(n => !allowed.Contains(n)).ToList();
        Assert.Empty(offenders);
    }

    [Fact]
    public void No_public_razor_file_writes_a_search_url_by_hand()
    {
        foreach (var folder in new[] { "Pages", "Shared", "Layout" })
        {
            foreach (var file in Directory.EnumerateFiles(Web($"Components/{folder}"), "*.razor"))
            {
                var text = File.ReadAllText(file);
                Assert.False(text.Contains("/search?") || text.Contains("returnUrl="), Path.GetFileName(file));
            }
        }
    }

    [Fact]
    public void The_contract_copy_states_the_version_the_code_implements_and_the_old_helper_is_gone()
    {
        Assert.Contains($"Contract version: {BeautifulDay.Web.SearchContract.SearchContractInfo.Version}", File.ReadAllText(RepoRoot.Combine("docs", "contracts", "SEARCH_URL_CONTRACT.md")));
        Assert.False(File.Exists(Web("Common/SearchLinks.cs")));
    }}
