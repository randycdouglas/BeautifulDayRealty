using System.Net;

namespace BeautifulDay.Tests;

public class HomePageTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private async Task<AngleSharp.Html.Dom.IHtmlDocument> GetHomeAsync()
    {
        var response = await factory.CreateSiteClient().GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await factory.GetDocAsync("/");
    }

    [Fact]
    public async Task Home_has_one_h1_with_the_tagline()
    {
        var doc = await GetHomeAsync();
        var h1s = doc.QuerySelectorAll("h1");
        Assert.Single(h1s);
        Assert.Equal("Every beautiful day begins with home.", System.Text.RegularExpressions.Regex.Replace(h1s[0].TextContent, @"\s+", " ").Trim());
        Assert.Equal("en", doc.DocumentElement.GetAttribute("lang"));
        Assert.Equal("Beautiful Day Realty | Houma & South Louisiana Real Estate", doc.Title);
    }

    [Fact]
    public async Task Home_header_has_the_unchanged_logo_with_alt_text_and_dimensions()
    {
        var doc = await GetHomeAsync();
        var img = Assert.Single(doc.QuerySelectorAll("header img"));
        Assert.EndsWith("/images/BeautifulDayRealty_logo.webp", img.GetAttribute("src"));
        Assert.Equal("Beautiful Day Realty, LLC", img.GetAttribute("alt"));
        Assert.Equal("2000", img.GetAttribute("width"));
        Assert.Equal("990", img.GetAttribute("height"));
        Assert.NotNull(doc.QuerySelector("header.site-header.surface-dark img.brand-logo"));
    }

    [Fact]
    public async Task Home_is_noindex_outside_production()
    {
        var doc = await GetHomeAsync();
        Assert.NotNull(doc.QuerySelector("meta[name=robots][content=noindex]"));
    }

    [Fact]
    public async Task Home_references_nothing_on_another_origin()
    {
        var doc = await GetHomeAsync();
        var urls = doc.QuerySelectorAll("[src],[href]")
            .Where(e => e.LocalName is "link" or "img" or "script" or "source" or "iframe" && e.GetAttribute("rel") != "canonical")
            .Select(e => e.GetAttribute("src") ?? e.GetAttribute("href") ?? "");
        foreach (var url in urls)
        {
            Assert.False(url.StartsWith("//") || url.Contains("://"), "Cross-origin reference: " + url);
        }
        Assert.Empty(doc.QuerySelectorAll("script[src]"));
        Assert.Empty(doc.QuerySelectorAll("script:not([type='application/ld+json'])")); // structured data is the only script element
    }

    [Fact]
    public async Task Home_preloads_dm_sans_and_links_the_stylesheet()
    {
        var doc = await GetHomeAsync();
        Assert.Contains(doc.QuerySelectorAll("link[rel=preload][as=font]"), l => l.GetAttribute("href")!.Contains("dm-sans"));
        Assert.Contains(doc.QuerySelectorAll("link[rel=stylesheet]"), l => l.GetAttribute("href")!.Contains("site"));
    }

    [Fact]
    public async Task Healthz_is_ok()
    {
        var response = await factory.CreateSiteClient().GetAsync("/healthz");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
