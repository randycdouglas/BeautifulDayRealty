using System.Net;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

public class CommunityAdminTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private readonly Task<AdminSession> admin = AdminSession.SignedInAsync(factory);

    private async Task<SiteDbContext> DbAsync() => await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();

    private async Task ResetAsync()
    {
        await using var db = await DbAsync();
        foreach (var slug in new[] { "houma", "bayou-cane", "thibodaux", "west-end" })
        {
            var page = await db.SitePages.SingleAsync(p => p.Key == "community-" + slug);
            page.Published = slug != "west-end"; page.HeroMediaId = null; page.CardMediaId = null;
        }
        (await db.SitePages.SingleAsync(p => p.Key == "communities")).CardMediaId = null;
        await db.SaveChangesAsync();
        factory.Services.GetRequiredService<SiteContent>().Invalidate();
    }

    private static Dictionary<string, string?> Values(string name, string headline, string line = "A short introduction.", string body = "", string? published = "on", string? hero = "", string? card = "", string? confirmed = null) => new()
    {
        ["Name"] = name, ["Title"] = name + " Real Estate | Beautiful Day Realty", ["MetaDescription"] = "About " + name + ".",
        ["Headline"] = headline, ["HeroLine"] = line, ["Body"] = body, ["HeroMediaId"] = hero, ["CardMediaId"] = card,
        ["PhotoLocationConfirmed"] = confirmed, ["Published"] = published,
    };

    private async Task<HttpResponseMessage> SaveAsync(string slug, Dictionary<string, string?> values) =>
        await (await admin).SubmitAsync("/admin/communities/" + slug, "community-edit", values);

    [Fact]
    public async Task The_index_lists_the_four_communities_with_status_and_the_nav_link()
    {
        await ResetAsync();
        var doc = await (await admin).GetDocAsync("/admin/communities");
        var rows = doc.QuerySelectorAll("tbody tr").ToList();
        Assert.Equal(4, rows.Count);
        Assert.Equal(["Houma", "Bayou Cane", "Thibodaux", "West End"], rows.Select(r => r.QuerySelector("th")!.TextContent.Trim()));
        Assert.Equal(["Public", "Public", "Public", "Hidden"], rows.Select(r => r.QuerySelectorAll("td")[1].TextContent.Trim()));
        Assert.All(rows, r => Assert.Equal("none: text layout", r.QuerySelectorAll("td")[2].TextContent.Trim()));
        Assert.Contains(doc.QuerySelectorAll("header.admin-header a"), a => a.GetAttribute("href") == "/admin/communities");
    }

    [Fact]
    public async Task Editing_saves_the_page_row_and_the_blocks_and_an_optional_body_appears_on_the_public_page()
    {
        await ResetAsync();
        var response = await SaveAsync("houma", Values("Houma", "Life in Houma", "A new line.", "Downtown has a **walkable** core."));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using (var db = await DbAsync())
        {
            Assert.Equal("A new line.", (await db.ContentBlocks.SingleAsync(b => b.Key == "community-houma.1.body")).Text);
            Assert.Equal("Downtown has a **walkable** core.", (await db.ContentBlocks.SingleAsync(b => b.Key == "community-houma.2.body")).Text);
        }
        var page = await factory.GetDocAsync("/communities/houma");
        Assert.Contains("walkable", page.QuerySelector("main")!.TextContent);
        Assert.NotNull(page.QuerySelector("main strong"));
        // Clearing it hides it again.
        await SaveAsync("houma", Values("Houma", "Life in Houma", "A new line.", ""));
        Assert.DoesNotContain("walkable", (await factory.GetDocAsync("/communities/houma")).QuerySelector("main")!.TextContent);
    }

    [Fact]
    public async Task Publishing_without_a_heading_is_refused_and_changes_nothing()
    {
        await ResetAsync();
        var response = await SaveAsync("west-end", Values("West End", "", published: "on"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("heading", await response.Content.ReadAsStringAsync());
        await using var db = await DbAsync();
        Assert.False((await db.SitePages.AsNoTracking().SingleAsync(p => p.Key == "community-west-end")).Published);
    }

    [Fact]
    public async Task A_photograph_needs_the_location_confirmation_a_known_source_and_a_description()
    {
        await ResetAsync();
        var good = await factory.AddPortraitAsync(MediaSource.OwnerSupplied, "A bayou scene");
        var unknown = await factory.AddPortraitAsync(MediaSource.Unknown, "A scene of unknown source");

        var unconfirmed = await SaveAsync("houma", Values("Houma", "Life in Houma", hero: good.Id.ToString()));
        Assert.Equal(HttpStatusCode.OK, unconfirmed.StatusCode);
        Assert.Contains("A generic photograph must not be labeled as a specific place", await unconfirmed.Content.ReadAsStringAsync());

        var noSource = await SaveAsync("houma", Values("Houma", "Life in Houma", card: unknown.Id.ToString(), confirmed: "on"));
        Assert.Equal(HttpStatusCode.OK, noSource.StatusCode);
        Assert.Contains("Record where this photograph came from", await noSource.Content.ReadAsStringAsync());
        await using (var db = await DbAsync()) Assert.Null((await db.SitePages.AsNoTracking().SingleAsync(p => p.Key == "community-houma")).HeroMediaId);

        var saved = await SaveAsync("houma", Values("Houma", "Life in Houma", hero: good.Id.ToString(), confirmed: "on"));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        await using (var db = await DbAsync()) Assert.Equal(good.Id, (await db.SitePages.AsNoTracking().SingleAsync(p => p.Key == "community-houma")).HeroMediaId);
        var index = await (await admin).GetDocAsync("/admin/communities");
        Assert.Contains("hero only", index.QuerySelector("tbody tr")!.TextContent);
        await ResetAsync();
    }

    [Fact]
    public async Task A_banned_phrase_blocks_the_save_and_names_the_phrase()
    {
        await ResetAsync();
        var response = await SaveAsync("houma", Values("Houma", "Life in Houma", body: "This is a safe neighborhood with good schools."));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("safe neighborhood", html);
        await using var db = await DbAsync();
        Assert.False(await db.ContentBlocks.AnyAsync(b => b.Key == "community-houma.2.body"));
    }

    [Fact]
    public async Task Publishing_west_end_through_the_editor_makes_it_public()
    {
        await ResetAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/communities/west-end")).StatusCode);
        var response = await SaveAsync("west-end", Values("West End", "Life in West End", published: "on"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateSiteClient().GetAsync("/communities/west-end")).StatusCode);
        Assert.Equal(4, (await factory.GetDocAsync("/communities")).QuerySelectorAll("li.tile--text").Length);
        await ResetAsync();
    }

    [Fact]
    public async Task The_region_photograph_is_saved_and_a_photograph_with_no_source_is_refused()
    {
        await ResetAsync();
        var good = await factory.AddPortraitAsync(MediaSource.OwnerSupplied, "A bayou scene");
        var unknown = await factory.AddPortraitAsync(MediaSource.Unknown, "Somewhere");
        var refused = await (await admin).SubmitAsync("/admin/communities", "community-region", new() { ["RegionMediaId"] = unknown.Id.ToString() });
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.Contains("Record where this photograph came from under Photos first.", await refused.Content.ReadAsStringAsync());
        var saved = await (await admin).SubmitAsync("/admin/communities", "community-region", new() { ["RegionMediaId"] = good.Id.ToString() });
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        await using (var db = await DbAsync()) Assert.Equal(good.Id, (await db.SitePages.AsNoTracking().SingleAsync(p => p.Key == "communities")).CardMediaId);
        await ResetAsync();
    }

    [Fact]
    public async Task An_unknown_slug_is_404_and_the_generic_lists_leave_out_the_community_rows()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await (await admin).GetAsync("/admin/communities/nowhere")).StatusCode);
        var pages = await (await admin).GetDocAsync("/admin/pages");
        Assert.DoesNotContain(pages.QuerySelectorAll("tbody th a"), a => a.TextContent.StartsWith("community-"));
        Assert.Contains(pages.QuerySelectorAll("tbody th a"), a => a.TextContent == "communities");
        var content = await (await admin).GetDocAsync("/admin/content");
        Assert.DoesNotContain(content.QuerySelectorAll("ul.group-list a"), a => a.GetAttribute("href")!.Contains("community-"));
        var dash = await (await admin).GetDocAsync("/admin");
        Assert.Contains("public", dash.QuerySelector("#communities-heading")!.ParentElement!.TextContent);
        Assert.DoesNotContain("community-west-end", dash.QuerySelector("#drafts-heading")!.ParentElement!.InnerHtml);
    }
}
