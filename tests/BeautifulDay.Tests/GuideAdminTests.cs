using System.Net;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

public class GuideAdminTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private readonly Task<AdminSession> admin = AdminSession.SignedInAsync(factory);

    private async Task<SiteDbContext> DbAsync() => await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();

    private Task ResetAsync() => GuideTestHelpers.ResetAsync(factory);

    private static Dictionary<string, string?> Values(string title = "Working in South Louisiana", string body = "A short article.\n\n## A heading\n\nMore text.", string author = "Beautiful Day Realty",
        string reviewed = "2026-12-08", string sources = "Louisiana Workforce Commission | https://www.laworks.net/", string? published = null, string summary = "A summary.") => new()
    {
        ["Headline"] = title, ["Title"] = title + " | Beautiful Day Realty", ["MetaDescription"] = "About work.", ["Summary"] = summary, ["Body"] = body,
        ["Author"] = author, ["ReviewedOn"] = reviewed, ["Sources"] = sources, ["HeroMediaId"] = "", ["Published"] = published,
    };

    private async Task<HttpResponseMessage> SaveAsync(string slug, Dictionary<string, string?> values) =>
        await (await admin).SubmitAsync("/admin/guides/" + slug, "guide-edit", values);

    [Fact]
    public async Task The_index_lists_six_guides_as_drafts_with_edit_and_preview_links_and_the_nav_link()
    {
        await ResetAsync();
        var doc = await (await admin).GetDocAsync("/admin/guides");
        var rows = doc.QuerySelectorAll("tbody tr").ToList();
        Assert.Equal(6, rows.Count);
        Assert.Equal("Flood zones and insurance in South Louisiana", rows[0].QuerySelector("th")!.TextContent.Trim());
        Assert.All(rows, r => Assert.Equal("Draft", r.QuerySelectorAll("td")[1].TextContent.Trim()));
        Assert.All(rows, r => Assert.Equal("–", r.QuerySelectorAll("td")[2].TextContent.Trim()));
        Assert.Contains(rows[0].QuerySelectorAll("a"), a => a.GetAttribute("href") == "/admin/guides/flood-zones-insurance/preview");
        Assert.Contains(rows[0].QuerySelectorAll("a"), a => a.GetAttribute("href") == "/admin/guides/flood-zones-insurance");
        Assert.Contains(doc.QuerySelectorAll("header.admin-header a"), a => a.GetAttribute("href") == "/admin/guides");
    }

    [Fact]
    public async Task A_published_guide_with_a_problem_is_listed_as_not_shown_with_the_reason()
    {
        await ResetAsync();
        await GuideTestHelpers.SetAsync(factory, "jobs", true, reviewed: "2099-01-01");
        var doc = await (await admin).GetDocAsync("/admin/guides");
        var row = doc.QuerySelectorAll("tbody tr").Single(r => r.QuerySelector("th")!.TextContent.Contains("Working in South Louisiana"));
        Assert.Contains("Published but not shown:", row.TextContent);
        Assert.Contains("The reviewed date is in the future.", row.TextContent);
        await ResetAsync();
    }

    [Fact]
    public async Task A_draft_saves_with_gaps_and_the_values_come_back()
    {
        await ResetAsync();
        var response = await SaveAsync("jobs", Values(reviewed: "", sources: "Louisiana Workforce Commission |"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using (var db = await DbAsync())
        {
            Assert.Equal("Louisiana Workforce Commission |", (await db.ContentBlocks.SingleAsync(b => b.Key == "guide-jobs.sources")).Text);
            Assert.False((await db.SitePages.AsNoTracking().SingleAsync(p => p.Key == "guide-jobs")).Published);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/guides/jobs")).StatusCode);
        var form = await (await admin).GetDocAsync("/admin/guides/jobs");
        Assert.Equal("A short article.\n\n## A heading\n\nMore text.", form.QuerySelector("textarea#Body")!.TextContent.Trim().Replace("\r\n", "\n"));
        await ResetAsync();
    }

    [Fact]
    public async Task Publishing_a_complete_guide_makes_it_public_and_the_page_shows_the_saved_text()
    {
        await ResetAsync();
        var response = await SaveAsync("jobs", Values(published: "on"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var page = await factory.GetDocAsync("/guides/jobs");
        Assert.Equal("Working in South Louisiana", page.QuerySelector("h1")!.TextContent.Trim());
        Assert.Contains("Reviewed December 2026", page.QuerySelector(".guide__meta")!.TextContent);
        Assert.Equal("A heading", page.QuerySelector("article .guide__body h3")!.TextContent.Trim());
        await ResetAsync();
    }

    [Fact]
    public async Task Publishing_with_a_missing_date_or_address_is_refused_with_the_reasons_and_keeps_the_typed_values()
    {
        await ResetAsync();
        var noDate = await SaveAsync("jobs", Values(reviewed: "2099-01-01", published: "on", title: "My typed title"));
        Assert.Equal(HttpStatusCode.OK, noDate.StatusCode);
        var html = await noDate.Content.ReadAsStringAsync();
        Assert.Contains("The reviewed date cannot be in the future.", html);
        Assert.Contains("My typed title", html);
        var noAddress = await SaveAsync("jobs", Values(sources: "Louisiana Workforce Commission |", published: "on"));
        Assert.Equal(HttpStatusCode.OK, noAddress.StatusCode);
        Assert.Contains("has no address.", await noAddress.Content.ReadAsStringAsync());
        await using var db = await DbAsync();
        Assert.False((await db.SitePages.AsNoTracking().SingleAsync(p => p.Key == "guide-jobs")).Published);
        Assert.NotEqual("My typed title", (await db.ContentBlocks.AsNoTracking().SingleAsync(b => b.Key == "guide-jobs.1.headline")).Text);
    }

    [Fact]
    public async Task A_banned_phrase_percentage_or_dollar_figure_a_bad_address_and_a_future_date_each_block_the_save()
    {
        await ResetAsync();
        var phrase = await SaveAsync("jobs", Values(body: "This area is guaranteed to stay dry."));
        Assert.Equal(HttpStatusCode.OK, phrase.StatusCode);
        Assert.Contains("guaranteed", await phrase.Content.ReadAsStringAsync());
        var percent = await SaveAsync("jobs", Values(body: "Premiums fell 20% last year."));
        Assert.Equal(HttpStatusCode.OK, percent.StatusCode);
        Assert.Contains("Guides must not state percentages or dollar figures.", await percent.Content.ReadAsStringAsync());
        var dollars = await SaveAsync("jobs", Values(body: "It costs $500 a year."));
        Assert.Contains("Guides must not state percentages or dollar figures.", await dollars.Content.ReadAsStringAsync());
        var http = await SaveAsync("jobs", Values(sources: "Somewhere | http://example.org/"));
        Assert.Contains("must start with https://", await http.Content.ReadAsStringAsync());
        var future = await SaveAsync("jobs", Values(reviewed: DateTime.UtcNow.AddYears(1).ToString("yyyy-MM-dd")));
        Assert.Contains("cannot be in the future", await future.Content.ReadAsStringAsync());
        await using var db = await DbAsync();
        Assert.DoesNotContain("guaranteed", (await db.ContentBlocks.AsNoTracking().SingleAsync(b => b.Key == "guide-jobs.2.body")).Text);
    }

    [Fact]
    public async Task The_preview_renders_a_draft_with_the_banner_and_requires_sign_in()
    {
        await ResetAsync();
        await GuideTestHelpers.SetAsync(factory, "flood-zones-insurance", false, reviewed: "", sources: "FEMA Flood Map Service Center |" + (char)10 + "FloodSmart, the National Flood Insurance Program | https://www.floodsmart.gov/");
        var doc = await (await admin).GetDocAsync("/admin/guides/flood-zones-insurance/preview");
        Assert.Contains("Preview. This is how the guide will read. It is not public until it is published.", doc.QuerySelector("main")!.TextContent);
        Assert.Contains("Flood zones and insurance in South Louisiana", doc.QuerySelector("h1")!.TextContent);
        Assert.Contains("Not reviewed yet", doc.QuerySelector(".guide__meta")!.TextContent);
        Assert.NotEmpty(doc.QuerySelectorAll("article h3"));
        Assert.Contains("(no address yet)", doc.QuerySelector(".guide__sources")!.TextContent);
        Assert.Contains(doc.QuerySelectorAll(".guide__sources a"), a => a.GetAttribute("href") == "https://www.floodsmart.gov/");
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/guides/flood-zones-insurance")).StatusCode);

        var anonymous = AdminSession.Anonymous(factory);
        var denied = await anonymous.GetAsync("/admin/guides/flood-zones-insurance/preview");
        Assert.True(denied.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound, denied.StatusCode.ToString());
        Assert.NotEqual(HttpStatusCode.OK, denied.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await (await admin).GetAsync("/admin/guides/nope/preview")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await (await admin).GetAsync("/admin/guides/nope")).StatusCode);
    }

    [Fact]
    public async Task The_generic_lists_leave_out_guide_rows_and_the_dashboard_counts_guides()
    {
        await ResetAsync();
        var pages = await (await admin).GetDocAsync("/admin/pages");
        Assert.DoesNotContain(pages.QuerySelectorAll("tbody th a"), a => a.TextContent.StartsWith("guide-"));
        Assert.Contains(pages.QuerySelectorAll("tbody th a"), a => a.TextContent == "guides");
        var content = await (await admin).GetDocAsync("/admin/content");
        Assert.DoesNotContain(content.QuerySelectorAll("ul.group-list a"), a => a.GetAttribute("href")!.Contains("guide-"));
        Assert.Contains(content.QuerySelectorAll("ul.group-list a"), a => a.GetAttribute("href")!.EndsWith("/guides") || a.GetAttribute("href")!.EndsWith("=guides") || a.TextContent.StartsWith("Guides"));
        var dash = await (await admin).GetDocAsync("/admin");
        Assert.Contains("0 public, 6 drafts", dash.QuerySelector("#guides-heading")!.ParentElement!.TextContent);
        Assert.DoesNotContain("guide-jobs", dash.QuerySelector("#drafts-heading")!.ParentElement!.InnerHtml);
    }
}
