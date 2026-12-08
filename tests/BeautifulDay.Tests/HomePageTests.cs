using System.Net;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BeautifulDay.Tests;

public class HomePageTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private HttpClient CreateClient() => factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
    });

    private async Task<AngleSharp.Html.Dom.IHtmlDocument> GetHomeAsync()
    {
        var response = await CreateClient().GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await new HtmlParser().ParseDocumentAsync(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Home_has_one_h1_with_the_tagline()
    {
        var doc = await GetHomeAsync();
        var h1s = doc.QuerySelectorAll("h1");
        Assert.Single(h1s);
        Assert.Equal("Every beautiful day begins with home.", h1s[0].TextContent.Trim());
        Assert.Equal("en", doc.DocumentElement.GetAttribute("lang"));
        Assert.Equal("Beautiful Day Realty | Houma & South Louisiana Real Estate", doc.Title);
    }

    [Fact]
    public async Task Home_has_one_logo_image_with_alt_text()
    {
        var doc = await GetHomeAsync();
        var imgs = doc.QuerySelectorAll("img");
        var img = Assert.Single(imgs);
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
            .Where(e => e.LocalName is "link" or "img" or "script" or "source" or "iframe")
            .Select(e => e.GetAttribute("src") ?? e.GetAttribute("href") ?? "");
        foreach (var url in urls)
        {
            Assert.False(url.StartsWith("//") || url.Contains("://"), "Cross-origin reference: " + url);
        }
        Assert.Empty(doc.QuerySelectorAll("script[src]"));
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
        var response = await CreateClient().GetAsync("/healthz");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
