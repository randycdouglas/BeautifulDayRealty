using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

/// <summary>A site whose canonical origin is a real https address, so return links can be sent (Development's is localhost, which never is).</summary>
public sealed class SearchSiteFactory : SiteFactory
{
    public const string Origin = "https://www.example-realty.com";

    protected override bool EverythingLive => true;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?> { ["Site:CanonicalOrigin"] = Origin, ["Admin:Hosts:0"] = "admin.example-realty.com" }));
    }

    public async Task SetBlockAsync(string key, string text)
    {
        var db = await Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        await using (db)
        {
            var block = await db.ContentBlocks.FirstOrDefaultAsync(b => b.Key == key);
            if (block is null) db.ContentBlocks.Add(new ContentBlock { Key = key, Text = text });
            else block.Text = text;
            await db.SaveChangesAsync();
        }
        Services.GetRequiredService<SiteContent>().Invalidate();
    }
}

public class SearchPagesTests(SearchSiteFactory factory) : IClassFixture<SearchSiteFactory>
{
    private const string Search = "https://search.example.com";

    private static readonly string[] Communities = ["houma", "bayou-cane", "thibodaux"];

    private async Task SetupAsync(string baseUrl, string key = "", bool sendReturn = true)
    {
        await factory.UpdateSettingsAsync(s => { s.SearchBaseUrl = baseUrl; s.SearchAccountKey = key; s.SearchSendReturnUrl = sendReturn; });
        foreach (var slug in Communities)
        {
            await factory.UpdatePageAsync("community-" + slug, p => { p.Published = true; });
            await factory.SetBlockAsync($"community-{slug}.search", "");
        }
    }

    private static IEnumerable<string> SearchHrefs(IHtmlDocument doc) =>
        doc.QuerySelectorAll("a[href]").Select(a => a.GetAttribute("href")!).Where(h => h.StartsWith(Search, StringComparison.Ordinal));

    private static readonly string[] SweepRoutes =
        [.. Spec.Routes, "/communities", "/communities/houma", "/communities/bayou-cane", "/communities/thibodaux", "/our-team", "/thanks/contact", "/this-page-does-not-exist"];

    [Fact]
    public async Task With_the_address_blank_no_public_page_links_off_site_and_home_goes_to_buy()
    {
        await SetupAsync("");
        foreach (var route in SweepRoutes)
        {
            var doc = await factory.GetDocAsync(route);
            var offSite = doc.QuerySelectorAll("a[href]").Where(a => a.Closest("footer") is null)
                .Select(a => a.GetAttribute("href")!).Where(h => Regex.IsMatch(h, @"^(https?:)?//", RegexOptions.IgnoreCase)).ToList();
            Assert.True(offSite.Count == 0, $"{route}: {string.Join(", ", offSite)}");
            Assert.DoesNotContain(doc.QuerySelectorAll("a[href]"), a => a.GetAttribute("href")!.Contains("search.", StringComparison.OrdinalIgnoreCase));
        }
        var home = await factory.GetDocAsync("/");
        Assert.Equal("/buy", home.QuerySelector(".hero .actions a")!.GetAttribute("href"));
        Assert.DoesNotContain("Search Homes", (await factory.GetDocAsync("/buy")).Body!.TextContent);
    }

    [Fact]
    public async Task A_non_https_address_behaves_as_blank()
    {
        await SetupAsync("http://search.example.com");
        Assert.Empty(SearchHrefs(await factory.GetDocAsync("/buy")));
        Assert.Equal("/buy", (await factory.GetDocAsync("/")).QuerySelector(".hero .actions a")!.GetAttribute("href"));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/buy")]
    [InlineData("/not-found")]
    [InlineData("/communities/houma")]
    [InlineData("/communities/bayou-cane")]
    [InlineData("/communities/thibodaux")]
    public async Task With_the_address_set_each_touchpoint_carries_exactly_one_search_link(string route)
    {
        await SetupAsync(Search);
        var doc = await factory.GetDocAsync(route);
        var links = doc.QuerySelectorAll("a[href]").Where(a => a.GetAttribute("href")!.StartsWith(Search, StringComparison.Ordinal)).ToList();
        if (route == "/") { Assert.Equal(2, links.Count); Assert.Single(links.Select(l => l.GetAttribute("href")).Distinct()); } // S12b: hero button plus the quick link, same address
        else Assert.Single(links);
        Assert.Contains("property search, external site", links[0].TextContent);
        Assert.Null(links[0].GetAttribute("target"));
    }

    [Fact]
    public async Task Other_routes_carry_no_search_link_even_with_the_address_set()
    {
        await SetupAsync(Search);
        foreach (var route in new[] { "/sell", "/relocate", "/rentals", "/contact", "/communities", "/our-team", "/privacy" })
            Assert.Empty(SearchHrefs(await factory.GetDocAsync(route)));
    }

    [Fact]
    public async Task Return_url_is_the_canonical_origin_plus_the_path_only()
    {
        await SetupAsync(Search);
        await factory.SetBlockAsync("community-houma.search", "city=Houma");
        var client = factory.CreateSiteClient();
        var html = await (await client.GetAsync("/communities/houma?utm_source=x&name=visitor")).Content.ReadAsStringAsync();
        var doc = await new AngleSharp.Html.Parser.HtmlParser().ParseDocumentAsync(html, default);
        Assert.Equal(Search + "/search?city=Houma&returnUrl=https%3A%2F%2Fwww.example-realty.com%2Fcommunities%2Fhouma", SearchHrefs(doc).Single());
        Assert.DoesNotContain("utm_source", SearchHrefs(doc).Single());
        Assert.Equal(Search + "/?returnUrl=https%3A%2F%2Fwww.example-realty.com%2Fbuy", SearchHrefs(await factory.GetDocAsync("/buy")).Single());
        Assert.Equal(Search + "/?returnUrl=https%3A%2F%2Fwww.example-realty.com%2F", SearchHrefs(await factory.GetDocAsync("/")).Distinct().Single()); // the hero button and the S12b quick link carry the same address
    }

    [Fact]
    public async Task Return_url_is_omitted_when_the_setting_is_off()
    {
        await SetupAsync(Search, sendReturn: false);
        Assert.Equal(Search + "/", SearchHrefs(await factory.GetDocAsync("/")).Distinct().Single()); // the hero button and the S12b quick link carry the same address
        Assert.Equal(Search + "/", SearchHrefs(await factory.GetDocAsync("/buy")).Single());
    }

    [Fact]
    public async Task Account_is_sent_only_when_a_valid_key_is_set()
    {
        await SetupAsync(Search, "beautifulday", sendReturn: false);
        Assert.Equal(Search + "/?account=beautifulday", SearchHrefs(await factory.GetDocAsync("/buy")).Single());
        await SetupAsync(Search, "Not Valid!", sendReturn: false);
        Assert.Equal(Search + "/", SearchHrefs(await factory.GetDocAsync("/buy")).Single());
        await SetupAsync(Search, "", sendReturn: false);
        Assert.DoesNotContain("account", SearchHrefs(await factory.GetDocAsync("/buy")).Single());
    }

    [Fact]
    public async Task A_community_with_a_stored_query_links_to_it_and_a_blank_or_invalid_one_to_the_search_home()
    {
        await SetupAsync(Search, sendReturn: false);
        await factory.SetBlockAsync("community-houma.search", "city=Houma");
        await factory.SetBlockAsync("community-thibodaux.search", "foo=bar&nothing=here");   // garbage stored by hand
        await factory.SetBlockAsync("community-bayou-cane.search", "");
        Assert.Equal(Search + "/search?city=Houma", SearchHrefs(await factory.GetDocAsync("/communities/houma")).Single());
        Assert.Equal(Search + "/", SearchHrefs(await factory.GetDocAsync("/communities/thibodaux")).Single());
        Assert.Equal(Search + "/", SearchHrefs(await factory.GetDocAsync("/communities/bayou-cane")).Single());
        // A stored value written by hand is canonicalized again on every read.
        await factory.SetBlockAsync("community-houma.search", "https://other.example.org/search?maxPrice=200000&city=Houma&account=x");
        Assert.Equal(Search + "/search?city=Houma&maxPrice=200000", SearchHrefs(await factory.GetDocAsync("/communities/houma")).Single());
        await factory.SetBlockAsync("community-houma.search", "http://x.example/search?city=Houma");
        Assert.Equal(Search + "/", SearchHrefs(await factory.GetDocAsync("/communities/houma")).Single());
    }

    [Fact]
    public async Task The_link_text_says_where_it_goes()
    {
        await SetupAsync(Search);
        var link = (await factory.GetDocAsync("/communities/houma")).QuerySelectorAll("a").Single(a => a.GetAttribute("href")!.StartsWith(Search));
        Assert.Contains("Search Houma homes", link.TextContent);
        Assert.NotNull(link.QuerySelector("span[aria-hidden='true']"));
    }

    [Fact]
    public async Task No_public_page_has_a_search_input_or_a_form_to_an_absolute_address()
    {
        await SetupAsync(Search);
        foreach (var route in SweepRoutes)
        {
            var html = await (await factory.CreateSiteClient().GetAsync(route)).Content.ReadAsStringAsync();
            Assert.DoesNotContain("<input type=\"search\"", html, StringComparison.OrdinalIgnoreCase);
            Assert.False(Regex.IsMatch(html, @"<form[^>]*\saction=""(https?:)?//", RegexOptions.IgnoreCase), route);
        }
    }

    [Fact]
    public async Task Search_links_are_the_only_new_external_links_and_make_no_request_from_the_server()
    {
        await SetupAsync(Search);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateSiteClient().GetAsync("/buy")).StatusCode); // would hang or fail if the page probed the address
    }
}
