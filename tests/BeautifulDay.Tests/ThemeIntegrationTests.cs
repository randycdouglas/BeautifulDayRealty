using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using BeautifulDay.Web.Themes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BeautifulDay.Tests;

internal static class ThemeDocs
{
    public static async Task<(HttpStatusCode Status, IHtmlDocument Doc, string Html)> GetAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        var html = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, await new AngleSharp.Html.Parser.HtmlParser().ParseDocumentAsync(html, default), html);
    }

    public static bool LinksSheet(IHtmlDocument doc, string fragment) => doc.QuerySelectorAll("link[rel=stylesheet]").Any(l => (l.GetAttribute("href") ?? "").Contains(fragment));

    /// <summary>Everything in the head that carries meaning for search and sharing, with the theme's own stylesheet, preloads, icons and color left out.</summary>
    public static List<string> Seo(IHtmlDocument doc) =>
        doc.Head!.Children.Where(e => !(e.LocalName == "link" && e.GetAttribute("rel") is "stylesheet" or "preload") && !(e.LocalName == "meta" && e.GetAttribute("name") == "theme-color") && !(e.LocalName == "link" && e.GetAttribute("rel") is "icon" or "apple-touch-icon"))
            .Select(e => e.OuterHtml.Replace("\r\n", "\n").Trim()).ToList();

    public static List<string> Outline(IHtmlDocument doc) => doc.QuerySelectorAll("h1,h2,h3,h4,h5,h6").Select(h => h.LocalName + ":" + string.Join(' ', h.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))).ToList();
}

/// <summary>S12 section 10.3: default and fallback, and "nothing but the look changes".</summary>
public class ThemeSiteTests(FullSiteFactory factory) : IClassFixture<FullSiteFactory>
{
    private async Task<List<string>> RoutesAsync() => await ClassicGoldenTests.RoutesAsync(factory);

    [Fact]
    public async Task A_database_without_a_theme_row_is_classic()
    {
        await factory.PrepareAsync();
        await factory.SetThemeAsync(null);
        var (_, doc, html) = await ThemeDocs.GetAsync(factory.CreateSiteClient(), "/");
        Assert.True(ThemeDocs.LinksSheet(doc, "site"));
        Assert.False(ThemeDocs.LinksSheet(doc, "signature"));
        Assert.Null(doc.Body!.GetAttribute("class"));
        Assert.NotNull(doc.QuerySelector("header.site-header.surface-dark"));
        Assert.DoesNotContain("bdr-signature", html);
        Assert.DoesNotContain("signature.css", html);
    }

    [Theory]
    [InlineData("does-not-exist", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(" Signature ", true)]
    [InlineData("SIGNATURE", true)]
    public async Task Unknown_values_give_classic_and_a_padded_or_upper_case_value_gives_signature(string stored, bool signature)
    {
        await factory.PrepareAsync();
        await factory.SetThemeAsync(stored);
        var response = await factory.CreateSiteClient().GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = await new AngleSharp.Html.Parser.HtmlParser().ParseDocumentAsync(await response.Content.ReadAsStringAsync(), default);
        Assert.Equal(signature ? "bdr-signature" : null, doc.Body!.GetAttribute("class"));
        await factory.SetThemeAsync(null);
    }

    [Fact]
    public async Task Signature_serves_every_route_with_its_usual_status_its_own_stylesheet_and_never_site_css()
    {
        var client = factory.CreateSiteClient();
        var routes = await RoutesAsync();
        await factory.SetThemeAsync(null);
        var classic = new Dictionary<string, HttpStatusCode>();
        foreach (var route in routes) classic[route] = (await client.GetAsync(route)).StatusCode;
        await factory.SetThemeAsync("signature");
        try
        {
            foreach (var route in routes)
            {
                var (status, doc, _) = await ThemeDocs.GetAsync(client, route);
                Assert.Equal(classic[route], status);
                Assert.Equal("bdr-signature", doc.Body!.GetAttribute("class"));
                Assert.True(ThemeDocs.LinksSheet(doc, "signature"), route);
                Assert.False(ThemeDocs.LinksSheet(doc, "site."), route);
                Assert.Equal("#203e36", doc.QuerySelector("meta[name=theme-color]")!.GetAttribute("content"));
                Assert.NotNull(doc.QuerySelector("header.site-header .links"));
                Assert.NotNull(doc.QuerySelector("footer"));
            }
            // Admin keeps its own look under every theme.
            var login = (await ThemeDocs.GetAsync(client, "/account/login")).Doc;
            Assert.True(ThemeDocs.LinksSheet(login, "site."));
            Assert.True(ThemeDocs.LinksSheet(login, "admin"));
            Assert.False(ThemeDocs.LinksSheet(login, "signature"));
            Assert.Null(login.Body!.GetAttribute("class"));
        }
        finally { await factory.SetThemeAsync(null); }
    }

    [Fact]
    public async Task Each_theme_links_its_own_icons_classic_keeps_the_root_files()
    {
        await factory.PrepareAsync();
        await factory.SetThemeAsync(null);
        var (_, classic, _) = await ThemeDocs.GetAsync(factory.CreateSiteClient(), "/");
        Assert.Equal("/favicon.ico", classic.QuerySelector("link[rel=icon]")!.GetAttribute("href"));
        Assert.Equal("/apple-touch-icon.png", classic.QuerySelector("link[rel=apple-touch-icon]")!.GetAttribute("href"));
        await factory.SetThemeAsync("signature");
        var (_, sig, _) = await ThemeDocs.GetAsync(factory.CreateSiteClient(), "/");
        Assert.Equal("/images/themes/signature/favicon.ico", sig.QuerySelector("link[rel=icon]")!.GetAttribute("href"));
        Assert.Equal("/images/themes/signature/apple-touch-icon.png", sig.QuerySelector("link[rel=apple-touch-icon]")!.GetAttribute("href"));
        var client = factory.CreateSiteClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/images/themes/signature/favicon.ico")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/images/themes/signature/apple-touch-icon.png")).StatusCode);
    }

    [Fact]
    public async Task Nothing_but_the_look_changes_search_data_headings_and_landmarks_are_identical()
    {
        var client = factory.CreateSiteClient();
        var routes = await RoutesAsync();
        var classic = new Dictionary<string, (IHtmlDocument Doc, List<string> Seo)>();
        await factory.SetThemeAsync(null);
        foreach (var route in routes) { var doc = (await ThemeDocs.GetAsync(client, route)).Doc; classic[route] = (doc, ThemeDocs.Seo(doc)); }
        var sitemapClassic = (await client.GetAsync("/sitemap.xml")).StatusCode; // 404 on an unlaunched site; the launched sitemap is compared in the preview tests
        var robotsClassic = await (await client.GetAsync("/robots.txt")).Content.ReadAsStringAsync();
        await factory.SetThemeAsync("signature");
        try
        {
            foreach (var route in routes)
            {
                var doc = (await ThemeDocs.GetAsync(client, route)).Doc;
                Assert.Equal(classic[route].Seo, ThemeDocs.Seo(doc));
                Assert.Equal(classic[route].Doc.Title, doc.Title);
                Assert.Equal(ThemeDocs.Outline(classic[route].Doc), ThemeDocs.Outline(doc));
                Assert.Single(doc.QuerySelectorAll("h1"));
                Assert.Equal(classic[route].Doc.QuerySelectorAll("header").Length, doc.QuerySelectorAll("header").Length);
                Assert.Single(doc.QuerySelectorAll("main#main"));
                Assert.Single(doc.QuerySelectorAll("footer"));
                var first = doc.QuerySelector("a[href],button,summary,input,select,textarea,[tabindex]:not([tabindex='-1'])")!;
                Assert.Contains("skip-link", first.ClassList);
                Assert.Equal("#main", first.GetAttribute("href"));
                Assert.All(doc.QuerySelectorAll("nav"), n => Assert.False(string.IsNullOrWhiteSpace(n.GetAttribute("aria-label"))));
                Assert.All(doc.QuerySelectorAll("img"), i => Assert.False(string.IsNullOrWhiteSpace(i.GetAttribute("src")), route));
            }
            Assert.Equal(sitemapClassic, (await client.GetAsync("/sitemap.xml")).StatusCode);
            Assert.Equal(robotsClassic, await (await client.GetAsync("/robots.txt")).Content.ReadAsStringAsync());
        }
        finally { await factory.SetThemeAsync(null); }
    }

    [Fact]
    public async Task Blank_data_and_pages_that_are_not_live_stay_hidden_in_signature()
    {
        var client = factory.CreateSiteClient();
        await factory.SetThemeAsync("signature");
        try
        {
            await factory.UpdateSettingsAsync(s => { s.PhoneVerified = false; });
            foreach (var route in new[] { "/", "/contact", "/buy" })
                Assert.DoesNotContain("tel:", (await ThemeDocs.GetAsync(client, route)).Html);

            await factory.UpdatePageAsync("communities", p => p.Published = false);
            foreach (var route in new[] { "/", "/buy" })
            {
                var doc = (await ThemeDocs.GetAsync(client, route)).Doc;
                Assert.DoesNotContain(doc.QuerySelectorAll("header a, footer a, .quick-links a"), a => a.GetAttribute("href") == "/communities");
            }
            // The header's fifth item falls back to Guides while guides are public.
            Assert.Contains((await ThemeDocs.GetAsync(client, "/")).Doc.QuerySelectorAll("header .links a"), a => a.GetAttribute("href") == "/guides");
        }
        finally
        {
            await factory.UpdatePageAsync("communities", p => p.Published = true);
            await factory.SetThemeAsync(null);
        }
    }

    [Fact]
    public async Task Without_a_search_address_signature_has_no_search_link_and_with_one_the_links_equal_classics()
    {
        var client = factory.CreateSiteClient();
        try
        {
            await factory.UpdateSettingsAsync(s => s.SearchBaseUrl = "");
            await factory.SetThemeAsync("signature");
            foreach (var route in new[] { "/", "/buy", "/communities/houma" })
            {
                var doc = (await ThemeDocs.GetAsync(client, route)).Doc;
                Assert.Empty(doc.QuerySelectorAll("a[href*='search.example.com'], form"));
            }
            await factory.UpdateSettingsAsync(s => s.SearchBaseUrl = "https://search.example.com");
            HashSet<string> SearchHrefs(IHtmlDocument d) => d.QuerySelectorAll("a[href^='https://search.example.com']").Select(a => a.GetAttribute("href")!).ToHashSet();
            foreach (var route in new[] { "/", "/buy", "/communities/houma" })
            {
                var signature = SearchHrefs((await ThemeDocs.GetAsync(client, route)).Doc);
                await factory.SetThemeAsync(null);
                var classic = SearchHrefs((await ThemeDocs.GetAsync(client, route)).Doc);
                await factory.SetThemeAsync("signature");
                Assert.NotEmpty(classic);
                Assert.Equal(classic, signature);
            }
        }
        finally
        {
            await factory.UpdateSettingsAsync(s => s.SearchBaseUrl = "https://search.example.com");
            await factory.SetThemeAsync(null);
        }
    }
}

/// <summary>The four lead forms behave the same in both themes (S12 10.3).</summary>
public class ThemeFormTests(LeadSiteFactory factory) : IClassFixture<LeadSiteFactory>
{
    public static TheoryData<LeadKind, string> Cases()
    {
        var data = new TheoryData<LeadKind, string>();
        foreach (var kind in LeadForms.PublicSpecs.Select(s => s.Kind)) foreach (var theme in new[] { "classic", "signature" }) data.Add(kind, theme);
        return data;
    }

    [Theory, MemberData(nameof(Cases))]
    public async Task A_valid_post_saves_the_same_lead_and_redirects_to_the_same_thanks_page(LeadKind kind, string theme)
    {
        await factory.SetThemeAsync(theme);
        var name = LeadSamples.Unique();
        var sample = LeadSamples.For(kind, name);
        var response = await factory.PostFormAsync(AdminSession.Anonymous(factory), sample.Path, sample.FormName, sample.Values);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/thanks/{sample.Slug}", AdminSession.Location(response));
        var lead = Assert.Single(await factory.LeadsNamedAsync(name));
        Assert.Equal(kind, lead.Kind);
        Assert.Equal(sample.Path, lead.SourcePath);
        Assert.Equal(sample.ExtraKeys.OrderBy(k => k), LeadForms.ParseExtra(lead.Extra).Keys.OrderBy(k => k));
    }

    [Fact]
    public async Task An_invalid_post_shows_the_same_messages_with_the_same_ids_and_other_rules_answer_the_same()
    {
        async Task<(HttpStatusCode, List<string>, List<string>)> Run(string theme)
        {
            await factory.SetThemeAsync(theme);
            var session = AdminSession.Anonymous(factory);
            var response = await factory.PostFormAsync(session, "/contact", "lead-contact", new() { ["Name"] = "Pat", ["Email"] = "", ["Phone"] = "abc", ["Interest"] = "Sell", ["Message"] = "Kept" });
            var doc = await AdminSession.ParseAsync(response);
            var summary = doc.QuerySelectorAll(".lead-form .error-summary a").Select(a => a.GetAttribute("href") + "|" + a.TextContent.Trim()).ToList();
            var inline = doc.QuerySelectorAll(".validation-message").Select(p => p.Id + "|" + p.TextContent.Trim()).ToList();
            return (response.StatusCode, summary, inline);
        }
        var classic = await Run("classic");
        var signature = await Run("signature");
        Assert.Equal(HttpStatusCode.OK, signature.Item1);
        Assert.Equal(classic.Item2, signature.Item2);
        Assert.Equal(classic.Item3, signature.Item3);
        Assert.NotEmpty(signature.Item2);

        // No token: the same bare 400 in both themes.
        foreach (var theme in new[] { "classic", "signature" })
        {
            await factory.SetThemeAsync(theme);
            Assert.Equal(HttpStatusCode.BadRequest, (await AdminSession.Anonymous(factory).PostBareAsync("/contact", new() { ["Name"] = "x" })).StatusCode);
        }
        await factory.SetThemeAsync(null);
    }
}

/// <summary>Appearance, publish and rollback (S12 10.3), on the development host where one site serves both roles.</summary>
public class ThemeAdminTests(FullSiteFactory factory) : IClassFixture<FullSiteFactory>
{
    [Fact]
    public async Task Appearance_needs_sign_in()
    {
        var response = await AdminSession.Anonymous(factory).GetAsync("/admin/appearance");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/account/login", AdminSession.Location(response));
        Assert.Equal(HttpStatusCode.Redirect, (await AdminSession.Anonymous(factory).GetAsync("/admin/appearance/use/signature")).StatusCode);
    }

    [Fact]
    public async Task Appearance_lists_classic_then_signature_with_one_in_use_card_and_no_use_button_on_it()
    {
        await factory.PrepareAsync();
        await factory.SetThemeAsync(null);
        var admin = await AdminSession.SignedInAsync(factory);
        var doc = await admin.GetDocAsync("/admin/appearance");
        Assert.Equal("Appearance", doc.QuerySelector("h1")!.TextContent);
        var cards = doc.QuerySelectorAll(".theme-card").ToList();
        Assert.Equal(["Classic", "Signature — Evergreen & Gold"], cards.Select(c => c.QuerySelector("h2")!.TextContent).ToArray());
        Assert.All(cards, c => { Assert.Equal("", c.QuerySelector("img")!.GetAttribute("alt")); Assert.NotNull(c.QuerySelector("form[action=\"/admin/appearance/preview\"] input[name=theme]")); });
        Assert.Single(doc.QuerySelectorAll(".theme-card__current"));
        Assert.Contains("In use now", cards[0].TextContent);
        Assert.Null(cards[0].QuerySelector("a.button"));
        Assert.Equal("/admin/appearance/use/signature", cards[1].QuerySelector("a.button")!.GetAttribute("href"));
        Assert.Contains("opens in a new tab", cards[1].QuerySelector("form")!.TextContent);
        Assert.Equal("_blank", cards[1].QuerySelector("form")!.GetAttribute("target"));
        Assert.Null(doc.QuerySelectorAll("button").FirstOrDefault(b => b.TextContent.Contains("Switch back to Classic")));
        Assert.Contains("Visitors see: Classic.", doc.Body!.TextContent);
    }

    [Fact]
    public async Task The_confirm_page_rejects_unknown_ids_and_a_post_without_a_token_publishes_the_theme_and_clears_the_preview_cookie()
    {
        await factory.PrepareAsync();
        await factory.SetThemeAsync(null);
        var logs = new List<string>();
        using var app = factory.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddLogging(l => l.AddProvider(new ListLogger(logs)))));
        var admin = await AdminSession.SignedInAsync(app);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/admin/appearance/use/nope")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await admin.GetAsync("/admin/appearance/use/classic")).StatusCode); // already in use

        var page = await admin.GetDocAsync("/admin/appearance/use/signature");
        Assert.Equal("Use Signature — Evergreen & Gold?", page.QuerySelector("h1")!.TextContent);
        Assert.Contains("Visitors will see this theme right away. You can switch back at any time.", page.Body!.TextContent);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostBareAsync("/admin/appearance/use/signature", new() { ["_handler"] = "appearance-use" })).StatusCode);
        Assert.Null(ThemeSettings.Stored(await app.Services.GetRequiredService<SiteContent>().GetAsync()));

        var response = await admin.SubmitAsync("/admin/appearance/use/signature", "appearance-use", new());
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/admin/appearance?saved=1", AdminSession.Location(response));
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(ThemePreview.CookieName + "=") && c.Contains("expires=", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(logs, l => l.StartsWith("Theme changed from classic to signature by"));

        // The very next public request shows it, and the Appearance page says so.
        var site = app.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        var home = (await ThemeDocs.GetAsync(site, "/")).Doc;
        Assert.Equal("bdr-signature", home.Body!.GetAttribute("class"));
        var after = await admin.GetDocAsync("/admin/appearance?saved=1");
        Assert.Contains("Saved. The website now uses Signature", after.Body!.TextContent);
        Assert.Contains(after.QuerySelectorAll("button"), b => b.TextContent.Contains("Switch back to Classic"));
        Assert.Contains("In use now", after.QuerySelectorAll(".theme-card")[1].TextContent);
        Assert.Null(after.QuerySelectorAll(".theme-card")[1].QuerySelector("a.button"));

        // The choice survives a restart (a new host on the same database), and the generic Content screen does not list it.
        using var restarted = factory.WithWebHostBuilder(_ => { });
        var again = await new AngleSharp.Html.Parser.HtmlParser().ParseDocumentAsync(await restarted.CreateClient(new() { BaseAddress = new Uri("https://localhost") }).GetStringAsync("/"), default);
        Assert.Equal("bdr-signature", again.Body!.GetAttribute("class"));
        Assert.DoesNotContain("site.theme", await (await admin.GetAsync("/admin/content")).Content.ReadAsStringAsync());
        Assert.DoesNotContain("site.theme", await (await admin.GetAsync("/admin/content/site")).Content.ReadAsStringAsync());

        // One click back to Classic: stored, immediate, and equal to the golden files.
        var back = await admin.SubmitAsync("/admin/appearance", "appearance-classic", new());
        Assert.Equal(HttpStatusCode.Redirect, back.StatusCode);
        Assert.Equal("classic", ThemeSettings.Stored(await app.Services.GetRequiredService<SiteContent>().GetAsync()));
        var client = site;
        foreach (var (route, file) in new[] { ("/", "home"), ("/buy", "buy"), ("/contact", "contact") })
        {
            var html = HtmlNormalizer.Normalize(await client.GetStringAsync(route));
            Assert.Equal(HtmlNormalizer.Normalize(File.ReadAllText(RepoRoot.Combine("tests", "BeautifulDay.Tests", "Fixtures", "classic-golden", file + ".html"))), html);
        }
        await app.SetThemeAsync(null);
    }

    [Fact]
    public async Task The_theme_service_refuses_an_unknown_id()
    {
        var registry = factory.Services.GetRequiredService<ThemeRegistry>();
        await Assert.ThrowsAsync<ArgumentException>(() => ThemeSettings.SaveAsync(factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>(), factory.Services.GetRequiredService<SiteContent>(), registry, "nope"));
    }

    private sealed class ListLogger(List<string> sink) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new L(sink);
        public void Dispose() { }
        private sealed class L(List<string> sink) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { lock (sink) sink.Add(formatter(state, exception)); }
        }
    }
}
