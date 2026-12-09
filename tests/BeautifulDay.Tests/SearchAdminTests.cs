using System.Net;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

public class SearchAdminTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private readonly Task<AdminSession> admin = AdminSession.SignedInAsync(factory);

    private async Task<SiteDbContext> DbAsync() => await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();

    private async Task<HttpResponseMessage> SaveSettingsAsync(Dictionary<string, string?> values) =>
        await (await admin).SubmitAsync("/admin/settings", "settings", values);

    private async Task<HttpResponseMessage> SaveCommunityAsync(string search) =>
        await (await admin).SubmitAsync("/admin/communities/houma", "community-edit", new()
        {
            ["Name"] = "Houma", ["Title"] = "Houma Real Estate | Beautiful Day Realty", ["Headline"] = "Life in Houma", ["HeroLine"] = "A short introduction.",
            ["Published"] = "on", ["SearchQuery"] = search,
        });

    private async Task<string?> StoredAsync()
    {
        await using var db = await DbAsync();
        return (await db.ContentBlocks.AsNoTracking().FirstOrDefaultAsync(b => b.Key == "community-houma.search"))?.Text;
    }

    [Fact]
    public async Task Saving_a_pasted_results_address_stores_the_canonical_query_and_clearing_removes_it()
    {
        var response = await SaveCommunityAsync("https://search.example.com/search?maxPrice=200000&city=Houma&account=x&returnUrl=https%3A%2F%2Fa.example%2F");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("city=Houma&maxPrice=200000", await StoredAsync());
        var page = await (await admin).GetDocAsync("/admin/communities/houma");
        Assert.Equal("city=Houma&maxPrice=200000", ((IHtmlInputElement)page.QuerySelector("#SearchQuery")!).Value);
        Assert.Equal(HttpStatusCode.Redirect, (await SaveCommunityAsync("?q=70360")).StatusCode);
        Assert.Equal("q=70360", await StoredAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await SaveCommunityAsync("")).StatusCode);
        Assert.Equal("", await StoredAsync());
    }

    [Theory]
    [InlineData("http://search.example.com/search?city=Houma", "The address must start with https://.")]
    [InlineData("https://search.example.com/homes/houma", "Preset and listing pages cannot be stored here.")]
    [InlineData("foo=1", "No search filter was recognized in that text.")]
    public async Task An_invalid_paste_is_refused_with_its_reason_keeps_the_typed_text_and_saves_nothing(string typed, string reason)
    {
        await SaveCommunityAsync("city=Houma");
        var response = await SaveCommunityAsync(typed);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = await AdminSession.ParseAsync(response);
        var input = (IHtmlInputElement)doc.QuerySelector("#SearchQuery")!;
        Assert.Equal(typed, input.Value);
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Contains("SearchQuery-error", input.GetAttribute("aria-describedby"));
        Assert.Contains(reason, doc.QuerySelector("#SearchQuery-error")!.TextContent);
        Assert.Equal("city=Houma", await StoredAsync());
        await SaveCommunityAsync("");
    }

    [Fact]
    public async Task The_community_test_link_shows_only_with_a_saved_address_and_a_stored_query()
    {
        await factory.UpdateSettingsAsync(s => s.SearchBaseUrl = "");
        await SaveCommunityAsync("city=Houma");
        var without = await (await admin).GetDocAsync("/admin/communities/houma");
        Assert.DoesNotContain("Test link", without.Body!.TextContent);
        await factory.UpdateSettingsAsync(s => { s.SearchBaseUrl = "https://search.example.com"; s.SearchSendReturnUrl = true; });
        var with = await (await admin).GetDocAsync("/admin/communities/houma");
        Assert.Contains(with.QuerySelectorAll("a"), a => a.GetAttribute("href") == "https://search.example.com/search?city=Houma");
        await factory.UpdateSettingsAsync(s => s.SearchBaseUrl = "");
        await SaveCommunityAsync("");
    }

    [Fact]
    public async Task The_settings_test_link_appears_only_for_a_saved_valid_address()
    {
        await SaveSettingsAsync(new() { ["SearchBaseUrl"] = "" });
        var blank = await (await admin).GetDocAsync("/admin/settings");
        Assert.DoesNotContain("Test link", blank.Body!.TextContent);
        Assert.Contains("No search address is set", blank.Body.TextContent);

        // An unsaved (refused) address does not produce a link.
        var refused = await SaveSettingsAsync(new() { ["SearchBaseUrl"] = "http://nope.example.com" });
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.DoesNotContain("Test link", (await AdminSession.ParseAsync(refused)).Body!.TextContent);

        Assert.Equal(HttpStatusCode.Redirect, (await SaveSettingsAsync(new() { ["SearchBaseUrl"] = "https://search.example.com" })).StatusCode);
        var saved = await (await admin).GetDocAsync("/admin/settings");
        Assert.Contains(saved.QuerySelectorAll("p.field__hint a"), a => a.GetAttribute("href") == "https://search.example.com/");
        await SaveSettingsAsync(new() { ["SearchBaseUrl"] = "" });
    }

    [Theory]
    [InlineData("Beautiful Day")]
    [InlineData("UPPER")]
    [InlineData("a/b")]
    public async Task The_account_key_shape_is_validated(string key)
    {
        var response = await SaveSettingsAsync(new() { ["SearchAccountKey"] = key });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("lower-case letters, digits, hyphens and underscores", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_well_formed_account_key_is_saved()
    {
        Assert.Equal(HttpStatusCode.Redirect, (await SaveSettingsAsync(new() { ["SearchAccountKey"] = "beautiful-day_1" })).StatusCode);
        Assert.Equal("beautiful-day_1", (await factory.Services.GetRequiredService<SiteContent>().GetAsync()).Settings.SearchAccountKey);
        await SaveSettingsAsync(new() { ["SearchAccountKey"] = "" });
    }
}
