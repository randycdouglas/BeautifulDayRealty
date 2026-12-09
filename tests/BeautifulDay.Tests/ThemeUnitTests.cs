using System.IO.Compression;
using System.Reflection;
using System.Text.RegularExpressions;
using BeautifulDay.Web.Components.Layout;
using BeautifulDay.Web.Components.Shared;
using BeautifulDay.Web.Themes;
using Microsoft.AspNetCore.Components;

namespace BeautifulDay.Tests;

/// <summary>S12 section 10.2: the registry, the overridable components, the stylesheet guards, logos, fonts and where the theme may be read.</summary>
public partial class ThemeUnitTests
{
    private const string Web = "src/BeautifulDay.Web";
    private static string R(string rel) => RepoRoot.Combine(rel.Split('/'));

    private static ThemeDefinition Fake(string key, Type? layout = null, IReadOnlyDictionary<Type, Type>? overrides = null) => new()
    {
        Key = key, DisplayName = key, Description = "x", Stylesheet = "css/site.css", Layout = layout ?? typeof(MainLayout), ThemeColor = "#000000", PreviewImage = "images/x.webp",
        Overrides = overrides ?? new Dictionary<Type, Type>(),
    };

    // ---- registry ----

    [Fact]
    public void Registry_lists_classic_first_and_exactly_the_two_ids()
    {
        var registry = new ThemeRegistry([SignatureTheme.Definition, ClassicTheme.Definition]);
        Assert.Equal(["classic", "signature"], registry.All.Select(t => t.Key).ToArray());
        Assert.Same(registry.Default, registry.All[0]);
    }

    [Theory]
    [InlineData(" Signature ", "signature")]
    [InlineData("SIGNATURE", "signature")]
    [InlineData("classic", "classic")]
    public void Find_trims_and_ignores_case(string stored, string expected) =>
        Assert.Equal(expected, new ThemeRegistry([ClassicTheme.Definition, SignatureTheme.Definition]).Find(stored)?.Key);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("nope")]
    public void Resolve_falls_back_to_classic(string? stored) =>
        Assert.Equal("classic", new ThemeRegistry([ClassicTheme.Definition, SignatureTheme.Definition]).Resolve(stored).Key);

    [Fact]
    public void Resolve_of_a_500_character_value_is_classic() =>
        Assert.Equal("classic", new ThemeRegistry([ClassicTheme.Definition, SignatureTheme.Definition]).Resolve(new string('x', 500)).Key);

    [Fact]
    public void The_constructor_rejects_every_invalid_registry()
    {
        Assert.Throws<InvalidOperationException>(() => new ThemeRegistry([SignatureTheme.Definition]));                       // no classic
        Assert.Throws<InvalidOperationException>(() => new ThemeRegistry([ClassicTheme.Definition, ClassicTheme.Definition])); // duplicate
        Assert.Throws<InvalidOperationException>(() => new ThemeRegistry([ClassicTheme.Definition, Fake("Bad Key")]));         // malformed
        Assert.Throws<InvalidOperationException>(() => new ThemeRegistry([ClassicTheme.Definition, Fake(new string('a', 51))]));
        Assert.Throws<InvalidOperationException>(() => new ThemeRegistry([ClassicTheme.Definition, Fake("x", layout: typeof(string))]));
        Assert.Throws<InvalidOperationException>(() => new ThemeRegistry([ClassicTheme.Definition, Fake("x", overrides: new Dictionary<Type, Type> { [typeof(Breadcrumbs)] = typeof(Breadcrumbs) })]));
        Assert.Throws<InvalidOperationException>(() => new ThemeRegistry([ClassicTheme.Definition, Fake("x", overrides: new Dictionary<Type, Type> { [typeof(Hero)] = typeof(ImageTile) })]));
        _ = new ThemeRegistry([ClassicTheme.Definition, Fake("another-theme")]); // a valid extra theme is accepted
    }

    // ---- overridable components ----

    [Fact]
    public void Overridable_components_derive_from_the_base_and_declare_no_cascading_parameter()
    {
        foreach (var type in ThemedComponents.Overridable)
        {
            Assert.True(type.IsSubclassOf(typeof(ThemedComponentBase)), type.Name);
            Assert.DoesNotContain(type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic), p => p.GetCustomAttribute<CascadingParameterAttribute>() is not null);
        }
    }

    [Fact]
    public void Every_override_is_a_subclass_and_adds_no_parameter()
    {
        foreach (var (key, value) in SignatureTheme.Definition.Overrides)
        {
            Assert.True(value.IsSubclassOf(key), value.Name);
            Assert.DoesNotContain(value.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly), p => p.GetCustomAttribute<ParameterAttribute>() is not null);
        }
    }

    // ---- stylesheet guards (every theme) ----

    public static TheoryData<string, string> Sheets => new()
    {
        { "classic", $"{Web}/wwwroot/css/site.css" },
        { "signature", $"{Web}/wwwroot/css/themes/signature.css" },
    };

    private static string TokenBlockRemoved(string theme, string css)
    {
        css = Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline);
        return theme == "classic"
            ? Regex.Replace(css, @":root\s*\{[^}]*\}", "", RegexOptions.Singleline)
            : Regex.Replace(css, @"\.bdr-signature\s*\{\s*--[^}]*\}", "", RegexOptions.Singleline);
    }

    [Theory, MemberData(nameof(Sheets))]
    public void Stylesheet_has_no_absolute_url_and_no_import(string theme, string path)
    {
        var css = File.ReadAllText(R(path));
        Assert.DoesNotContain("http:", css);
        Assert.DoesNotContain("https:", css);
        Assert.DoesNotContain("@import", css);
        Assert.DoesNotContain("fonts.googleapis", css);
        foreach (Match m in Regex.Matches(css, @"url\(([^)]*)\)")) Assert.Contains("/fonts/", m.Groups[1].Value);
        _ = theme;
    }

    private static readonly string[] NamedColours = ["white", "black", "red", "blue", "green", "gray", "grey", "silver", "gold", "transparent"];

    [Theory, MemberData(nameof(Sheets))]
    public void Stylesheet_has_no_colour_literal_outside_its_token_block(string theme, string path)
    {
        var css = TokenBlockRemoved(theme, File.ReadAllText(R(path)));
        var found = new HashSet<string>();
        foreach (Match m in Regex.Matches(css, @"#[0-9a-fA-F]{3,8}\b|\b(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch|color-mix)\(")) found.Add(m.Value);
        foreach (Match m in Regex.Matches(css, @"(?<![-\w(])(" + string.Join("|", NamedColours) + @")(?![-\w)])", RegexOptions.IgnoreCase)) found.Add(m.Value);
        Assert.Empty(found);
    }

    [Theory, MemberData(nameof(Sheets))]
    public void Font_family_is_declared_only_in_font_faces(string theme, string path)
    {
        var css = File.ReadAllText(R(path));
        var faces = Regex.Matches(css, @"@font-face\s*\{\s*font-family\s*:").Count;
        Assert.Equal(theme == "classic" ? 3 : 2, faces);
        Assert.Equal(faces, Regex.Matches(css, @"font-family\s*:(?!\s*var\()").Count);
    }

    [Theory, MemberData(nameof(Sheets))]
    public void Stylesheet_is_small_and_has_reduced_motion_and_print_blocks(string theme, string path)
    {
        var bytes = File.ReadAllBytes(R(path));
        using var ms = new MemoryStream();
        using (var gz = new GZipStream(ms, CompressionLevel.SmallestSize)) gz.Write(bytes);
        var gzipped = ms.ToArray().Length;
        Assert.True(gzipped <= 35 * 1024, $"{theme}: {gzipped} bytes gzipped");
        var css = File.ReadAllText(R(path));
        Assert.Matches(@"@media\s*\(prefers-reduced-motion:\s*reduce\)[^@]*transition:\s*none", css);
        Assert.Contains("@media print", css);
    }

    /// <summary>The top-level selectors of every style rule (inside @media too); @font-face is skipped.</summary>
    private static List<string> Selectors(string css)
    {
        css = Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline);
        var result = new List<string>();
        void Walk(string text)
        {
            var i = 0;
            while (i < text.Length)
            {
                var open = text.IndexOf('{', i);
                if (open < 0) break;
                var head = text[i..open].Trim();
                var depth = 1; var j = open + 1;
                while (j < text.Length && depth > 0) { if (text[j] == '{') depth++; else if (text[j] == '}') depth--; j++; }
                var body = text[(open + 1)..(j - 1)];
                if (head.StartsWith("@media")) Walk(body);
                else if (!head.StartsWith("@")) result.AddRange(SplitSelectors(head));
                i = j;
            }
        }
        Walk(css);
        return result;
    }

    private static IEnumerable<string> SplitSelectors(string list)
    {
        var depth = 0; var start = 0;
        for (var i = 0; i < list.Length; i++)
        {
            if (list[i] is '(' or '[') depth++;
            else if (list[i] is ')' or ']') depth--;
            else if (list[i] == ',' && depth == 0) { yield return list[start..i].Trim(); start = i + 1; }
        }
        yield return list[start..].Trim();
    }

    [Fact]
    public void Every_signature_selector_starts_with_the_body_class()
    {
        var selectors = Selectors(File.ReadAllText(R($"{Web}/wwwroot/css/themes/signature.css")));
        Assert.True(selectors.Count > 150);
        Assert.All(selectors, s => Assert.StartsWith(".bdr-signature", s));
    }

    [Fact]
    public void Signature_pins_the_five_reference_tokens()
    {
        string Token(string css, string name) => Regex.Match(css, @"--" + name + @"\s*:\s*(#[0-9a-fA-F]+)").Groups[1].Value.ToLowerInvariant();
        var reference = File.ReadAllText(R("docs/BDR-Signature/signature.css"));
        var ours = File.ReadAllText(R($"{Web}/wwwroot/css/themes/signature.css"));
        foreach (var name in new[] { "green", "gold", "ivory", "ink", "line" })
        {
            Assert.NotEqual("", Token(reference, name));
            Assert.Equal(Token(reference, name), Token(ours, name));
        }
    }

    [Fact]
    public void Signature_class_contract_covers_every_class_the_site_styles()
    {
        string Strip(string css) => Regex.Replace(css, @"/\*.*?\*/", "", RegexOptions.Singleline);
        HashSet<string> RuleClasses(string css) => Selectors(Strip(css)).SelectMany(s => Regex.Matches(s, @"\.([A-Za-z_][\w-]*)").Select(m => m.Groups[1].Value)).ToHashSet();
        var classic = RuleClasses(File.ReadAllText(R($"{Web}/wwwroot/css/site.css")));
        var signature = RuleClasses(File.ReadAllText(R($"{Web}/wwwroot/css/themes/signature.css")));
        var files = new[] { "Components/Shared", "Components/Pages" }.SelectMany(d => Directory.EnumerateFiles(R($"{Web}/{d}"), "*.razor", SearchOption.AllDirectories))
            .Append(R($"{Web}/Components/Layout/NoticeBar.razor")).Append(R($"{Web}/Components/Shared/SkipLink.razor"));
        var emitted = new HashSet<string>();
        foreach (var file in files)
            foreach (Match attr in Regex.Matches(File.ReadAllText(file), "class=\"([^\"]*)\""))
                foreach (Match word in Regex.Matches(Regex.Replace(attr.Groups[1].Value, @"@\([^)]*\)", " "), @"(?<![\w-])[a-z][a-z0-9_-]*(?![\w-])"))
                    emitted.Add(word.Value);
        var missing = emitted.Where(c => classic.Contains(c) && !signature.Contains(c) && !SignatureTheme.UnusedContractClasses.Contains(c)).OrderBy(c => c).ToList();
        Assert.True(missing.Count == 0, "Classes styled by Classic but not by Signature: " + string.Join(", ", missing));
    }

    // ---- contrast ----

    private static double Luminance(string hex)
    {
        var v = Convert.ToInt32(hex.TrimStart('#'), 16);
        double Channel(int c) { var s = c / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * Channel((v >> 16) & 255) + 0.7152 * Channel((v >> 8) & 255) + 0.0722 * Channel(v & 255);
    }

    private static double Ratio(string a, string b)
    {
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    [Theory]
    [InlineData("#292d2b", "#faf7ef", 12.0)]     // ink on ivory
    [InlineData("#292d2b", "#ffffff", 13.0)]     // ink on white
    [InlineData("#faf7ef", "#203e36", 10.0)]     // ivory on green
    [InlineData("#faf7ef", "#172f29", 12.0)]     // ivory on green-deep
    [InlineData("#ffffff", "#203e36", 11.0)]     // white on green
    [InlineData("#e1c48d", "#203e36", 6.5)]      // gold-light on green
    [InlineData("#c7a56b", "#203e36", 4.5)]      // gold on green
    [InlineData("#182e27", "#c7a56b", 5.5)]      // green-ink on gold
    [InlineData("#a47735", "#faf7ef", 3.0)]      // focus on ivory
    [InlineData("#a47735", "#ffffff", 3.0)]      // focus on white
    [InlineData("#e1c48d", "#172f29", 3.0)]      // gold-light on green-deep
    [InlineData("#767064", "#ffffff", 3.0)]      // field border on white
    [InlineData("#a12626", "#ffffff", 4.5)]      // error on white
    [InlineData("#203e36", "#ffffff", 11.0)]     // S12b quick link title: green on white
    [InlineData("#203e36", "#faf7ef", 10.0)]     // S12b quick link title on hover: green on ivory
    [InlineData("#75614e", "#faf8f4", 5.5)]      // S12b Classic quick links heading and arrow: accent on ivory
    [InlineData("#75614e", "#ffffff", 5.8)]      // S12c Classic panel heading and arrow: accent on white
    [InlineData("#242321", "#ffffff", 15.0)]     // S12c Classic panel title and description: ink on white
    [InlineData("#b88947", "#ffffff", 3.0)]      // S12c Classic focus ring on white
    public void Signature_color_pairs_meet_their_contrast(string foreground, string background, double minimum)
    {
        var ratio = Ratio(foreground, background);
        Assert.True(ratio >= minimum, $"{foreground} on {background} is {ratio:0.00}:1, needs {minimum}:1");
    }

    // ---- logos and fonts ----

    [Theory]
    [InlineData("logo-light.png")]
    [InlineData("logo-dark.png")]
    public void Signature_source_logos_equal_the_package_copies_byte_for_byte(string name) =>
        Assert.Equal(File.ReadAllBytes(R($"docs/BDR-Signature/assets/{name}")), File.ReadAllBytes(R($"{Web}/wwwroot/images/themes/signature/{name}")));

    [Fact]
    public void Classic_logo_is_untouched_and_signature_markup_uses_the_web_copies_at_their_real_size()
    {
        Assert.Equal(File.ReadAllBytes(R("docs/BDR-Signature/assets/logo-original.webp")), File.ReadAllBytes(R($"{Web}/wwwroot/images/BeautifulDayRealty_logo.webp")));
        foreach (var (file, razor) in new[] { ("logo-light-440.webp", "SignatureHeader.razor"), ("logo-dark-440.webp", "SignatureFooter.razor") })
        {
            var path = R($"{Web}/wwwroot/images/themes/signature/{file}");
            Assert.True(File.Exists(path), file);
            Assert.True(new FileInfo(path).Length < 40 * 1024);
            var text = File.ReadAllText(R($"{Web}/Components/Themes/Signature/{razor}"));
            Assert.Contains(file, text);
            Assert.Contains("width=\"440\" height=\"221\"", text);
        }
        Assert.InRange(440.0 / 221.0, 1532.0 / 768.0 - 0.01, 1532.0 / 768.0 + 0.01); // the original aspect ratio
    }

    [Fact]
    public void Playfair_is_woff2_with_its_license_and_each_theme_is_within_the_font_budget()
    {
        var dir = R($"{Web}/wwwroot/fonts");
        var playfair = File.ReadAllBytes(Path.Combine(dir, "playfair-display.woff2"));
        Assert.Equal("wOF2", System.Text.Encoding.ASCII.GetString(playfair, 0, 4));
        Assert.Contains("SIL Open Font License", File.ReadAllText(Path.Combine(dir, "OFL-PlayfairDisplay.txt")));
        var css = File.ReadAllText(R($"{Web}/wwwroot/css/themes/signature.css"));
        Assert.Contains("url('/fonts/playfair-display.woff2')", css);
        Assert.Contains("font-weight: 400 600", css);
        foreach (var theme in new[] { ClassicTheme.Definition, SignatureTheme.Definition })
        {
            var total = theme.FontPreloads.Sum(f => new FileInfo(Path.Combine(R($"{Web}/wwwroot"), f.Asset)).Length);
            Assert.True(total <= 160 * 1024, $"{theme.Key}: {total} bytes of fonts");
        }
    }

    // ---- where the theme may be read, and what the Signature files may not contain ----

    [Fact]
    public void The_theme_is_read_only_in_the_allowed_files()
    {
        var allowed = new[] { "App.razor", "Routes.razor", "ThemedComponentBase.cs", "ThemePreviewBar.razor" };
        foreach (var file in Directory.EnumerateFiles(R($"{Web}/Components"), "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".razor") || f.EndsWith(".cs")))
        {
            var rel = file.Replace('\\', '/');
            var text = File.ReadAllText(file);
            var ok = allowed.Contains(Path.GetFileName(file)) || rel.Contains("/Components/Admin/") || rel.Contains("/Components/Themes/");
            if (!ok) Assert.DoesNotContain("ThemeContext", text);
            if (rel.Contains("/Components/Pages/"))
            {
                Assert.DoesNotContain("bdr-signature", text);
                Assert.DoesNotContain("ThemeContext", text);
            }
        }
    }

    [Fact]
    public void The_theme_row_is_not_seeded_and_the_files_under_components_themes_are_clean()
    {
        Assert.DoesNotContain("site.theme", File.ReadAllText(R($"{Web}/Data/Seed/content.json")));
        Assert.DoesNotContain("site.theme", File.ReadAllText(R($"{Web}/Data/Seed/content-updates.json")));
        var phone = new Regex(@"\(?\b\d{3}\)?[\s.\-]\d{3}[\s.\-]\d{4}\b");
        foreach (var file in Directory.EnumerateFiles(R($"{Web}/Components/Themes"), "*.razor", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            Assert.False(phone.IsMatch(text), file);
            Assert.DoesNotContain("210 Edith", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("style=", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("<script", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("fonts.googleapis", text);
        }
    }
}
