using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;

namespace BeautifulDay.Tests;

public class ShellTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    public static TheoryData<string> Routes => new() { "/", "/does-not-exist" };

    [Fact]
    public async Task Unknown_route_is_a_404_with_the_shell()
    {
        var response = await factory.CreateSiteClient().GetAsync("/does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var doc = await factory.GetDocAsync("/does-not-exist");
        Assert.Equal("Page not found", doc.QuerySelector("h1")!.TextContent.Trim());
        Assert.Contains(doc.QuerySelectorAll("main a"), a => a.GetAttribute("href") == "/");
    }

    [Theory, MemberData(nameof(Routes))]
    public async Task One_h1_ordered_headings_and_landmarks(string path)
    {
        var doc = await factory.GetDocAsync(path);
        Assert.Single(doc.QuerySelectorAll("h1"));
        var level = 0;
        foreach (var h in doc.QuerySelectorAll("h1,h2,h3,h4,h5,h6"))
        {
            var n = h.LocalName[1] - '0';
            Assert.True(n <= level + 1, $"Heading {h.LocalName} jumps from level {level} on {path}");
            level = n;
        }
        Assert.Single(doc.QuerySelectorAll("header"));
        Assert.Single(doc.QuerySelectorAll("main"));
        Assert.Single(doc.QuerySelectorAll("footer"));
        // Every nav landmark is labeled (header menu and footer; none is rendered empty).
        Assert.All(doc.QuerySelectorAll("nav"), n => Assert.False(string.IsNullOrWhiteSpace(n.GetAttribute("aria-label"))));
        Assert.Equal("en", doc.DocumentElement.GetAttribute("lang"));
    }

    [Theory, MemberData(nameof(Routes))]
    public async Task Skip_link_is_the_first_focusable_and_targets_main(string path)
    {
        var doc = await factory.GetDocAsync(path);
        var first = doc.QuerySelector("a[href],button,summary,input,select,textarea,[tabindex]:not([tabindex='-1'])");
        Assert.NotNull(first);
        Assert.Contains("skip-link", first!.ClassList);
        Assert.Equal("#main", first.GetAttribute("href"));
        var main = doc.QuerySelector("main#main");
        Assert.NotNull(main);
        Assert.Equal("-1", main!.GetAttribute("tabindex"));
    }

    [Theory, MemberData(nameof(Routes))]
    public async Task Pages_have_description_and_canonical_where_expected(string path)
    {
        var doc = await factory.GetDocAsync(path);
        if (path == "/")
        {
            Assert.Equal("Buy, sell or relocate with personal guidance from Beautiful Day Realty in Houma, Louisiana.",
                doc.QuerySelector("meta[name=description]")!.GetAttribute("content"));
            Assert.Equal("https://localhost:7101/", doc.QuerySelector("link[rel=canonical]")!.GetAttribute("href"));
        }
        else
        {
            Assert.Null(doc.QuerySelector("link[rel=canonical]"));
        }
    }

    [Fact]
    public async Task No_internal_link_on_any_page_is_dead_and_unbuilt_routes_are_not_linked()
    {
        foreach (var path in new[] { "/", "/does-not-exist" })
        {
            var doc = await factory.GetDocAsync(path);
            foreach (var href in doc.QuerySelectorAll("a[href]").Select(a => a.GetAttribute("href")!).Distinct())
            {
                if (!href.StartsWith('/') || href.StartsWith("//")) continue;
                var response = await factory.CreateSiteClient().GetAsync(href);
                Assert.True(response.StatusCode == HttpStatusCode.OK, $"{href} (linked from {path}) returned {(int)response.StatusCode}");
            }
        }
        var home = await factory.GetDocAsync("/");
        Assert.DoesNotContain(home.QuerySelectorAll("a[href]"), a => a.GetAttribute("href") is "/our-team" or "/guides");
    }

    [Fact]
    public async Task Home_has_no_cta_whose_target_does_not_exist()
    {
        var doc = await factory.GetDocAsync("/");
        var hrefs = doc.QuerySelectorAll("main a").Select(a => a.GetAttribute("href")).ToArray();
        Assert.All(hrefs, h => Assert.Contains(h, new[] { "/contact", "/buy", "/sell", "/relocate", "/rentals", "/communities", "/communities/houma", "/communities/bayou-cane", "/communities/thibodaux", "/showing", "/home-valuation", "/relocation-guide" })); // S12b: the quick links
        Assert.Contains("/contact", hrefs);
        Assert.NotNull(doc.QuerySelector("main .closing-band h2"));
    }

    [Fact]
    public async Task Favicons_are_served()
    {
        var client = factory.CreateSiteClient();
        foreach (var path in new[] { "/favicon.ico", "/apple-touch-icon.png" })
        {
            var r = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        }
        var doc = await factory.GetDocAsync("/");
        Assert.NotNull(doc.QuerySelector("link[rel=icon][href='/favicon.ico']"));
        Assert.NotNull(doc.QuerySelector("link[rel=apple-touch-icon][href='/apple-touch-icon.png']"));
    }

    [Fact]
    public async Task Css_is_within_the_compressed_budget()
    {
        var bytes = await factory.CreateSiteClient().GetByteArrayAsync("/css/site.css");
        using var ms = new MemoryStream();
        using (var gz = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionLevel.SmallestSize, true))
        {
            gz.Write(bytes);
        }
        Assert.True(ms.Length <= 35 * 1024, $"site.css is {ms.Length} bytes gzipped");
    }
}

public class NavigationShellTests(AllLiveSiteFactory factory) : IClassFixture<AllLiveSiteFactory>
{
    [Fact]
    public async Task Live_nav_items_render_in_a_details_menu()
    {
        var doc = await factory.GetDocAsync("/");
        var menu = doc.QuerySelector("header details.site-nav-menu");
        var desktop = doc.QuerySelector("header ul.site-nav__desktop")!;
        Assert.Equal(new[] { "Buy", "Sell", "Rent", "Our Team", "Communities", "Let’s talk" }, desktop.QuerySelectorAll("a").Select(a => a.TextContent.Trim()).ToArray());
        Assert.NotNull(menu);
        Assert.Equal("summary", menu!.FirstElementChild!.LocalName);
        Assert.NotNull(doc.QuerySelector("header nav[aria-label=Primary] ul"));
        var labels = menu.QuerySelectorAll("a").Select(a => a.TextContent.Trim()).ToArray();
        Assert.Equal(new[] { "Buy", "Sell", "Rent", "Our Team", "Communities", "Let’s talk" }, labels);
        Assert.Equal("/communities", menu.QuerySelectorAll("a").First(a => a.TextContent.Trim() == "Communities").GetAttribute("href"));
        Assert.Empty(menu.QuerySelectorAll("a[aria-current]")); // "/" is not a nav item
        Assert.Empty(doc.QuerySelectorAll("script:not([type='application/ld+json'])"));
        Assert.NotNull(doc.QuerySelector("header a.button[href='/contact']"));
        Assert.Equal(5, doc.QuerySelectorAll("nav").Length); // primary + quick links (S12b) + footer Services, Company and Legal
    }
}
