using System.Net;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

public class AdminTeamTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private readonly Task<AdminSession> admin = AdminSession.SignedInAsync(factory);

    private async Task<Agent> AgentAsync(string slug)
    {
        await using var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        return await db.Agents.AsNoTracking().Include(a => a.PhotoMedia).SingleAsync(a => a.Slug == slug);
    }

    private async Task<string> IdAsync(string slug) => (await AgentAsync(slug)).Id.ToString();

    [Fact]
    public async Task Approve_is_impossible_without_a_portrait_and_a_forged_post_changes_nothing()
    {
        await factory.ResetAgentsAsync();
        var id = await IdAsync("karly-rodrigue");
        var doc = await (await admin).GetDocAsync($"/admin/team/{id}/approve");
        Assert.Empty(doc.QuerySelectorAll("main form button"));
        Assert.Contains("No card portrait is chosen", doc.QuerySelector("main")!.TextContent);
        // The form exists only on a page that can approve, so post the handler by hand from the editor's hide form shape.
        var forged = await (await admin).PostBareAsync($"/admin/team/{id}/approve?handler=team-approve", new() { ["_handler"] = "team-approve" });
        Assert.NotEqual(HttpStatusCode.Redirect, forged.StatusCode);
        Assert.False((await AgentAsync("karly-rodrigue")).Approved);

        // A stock photograph is refused too (it is not even offered), and a portrait chosen then turned to stock blocks approval.
        var portrait = await factory.AddPortraitAsync();
        await factory.UpdateAgentAsync("karly-rodrigue", a => a.PhotoMediaId = portrait.Id);
        await using (var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync())
        {
            (await db.Media.SingleAsync(m => m.Id == portrait.Id)).Source = MediaSource.Stock;
            await db.SaveChangesAsync();
        }
        factory.Services.GetRequiredService<SiteContent>().Invalidate();
        var stock = await (await admin).GetDocAsync($"/admin/team/{id}/approve");
        Assert.Empty(stock.QuerySelectorAll("main form button"));
        Assert.Contains("not acceptable", stock.QuerySelector("main")!.TextContent);
    }

    [Fact]
    public async Task The_portrait_selects_list_only_acceptable_photographs()
    {
        await factory.ResetAgentsAsync();
        var good = await factory.AddPortraitAsync(alt: "A good portrait");
        var stock = await factory.AddPortraitAsync(MediaSource.Stock, "A stock photograph");
        var unknown = await factory.AddPortraitAsync(MediaSource.Unknown, "An unknown photograph");
        var id = await IdAsync("angela-fanguy");
        var doc = await (await admin).GetDocAsync($"/admin/team/{id}");
        foreach (var select in new[] { "#PhotoMediaId", "#ProfilePhotoMediaId" })
        {
            var values = doc.QuerySelectorAll($"{select} option").Select(o => o.GetAttribute("value")).ToList();
            Assert.Contains(good.Id.ToString(), values);
            Assert.DoesNotContain(stock.Id.ToString(), values);
            Assert.DoesNotContain(unknown.Id.ToString(), values);
        }
    }

    [Fact]
    public async Task Approval_screen_shows_what_becomes_public_phone_status_and_never_shows_the_email()
    {
        await factory.ResetAgentsAsync();
        var portrait = await factory.AddPortraitAsync(alt: "Portrait of Sarah");
        await factory.UpdateAgentAsync("sarah-smith", a => { a.PhotoMediaId = portrait.Id; a.PhoneVerified = false; a.Email = "s@example.test"; });
        var id = await IdAsync("sarah-smith");
        var doc = await (await admin).GetDocAsync($"/admin/team/{id}/approve");
        var text = doc.QuerySelector("main")!.TextContent;
        Assert.Contains("Phone: not shown, not verified", text);
        Assert.Contains("Email: never shown", text);
        Assert.Contains("No biography", text);
        Assert.DoesNotContain("s@example.test", text);
        Assert.Equal("Portrait of Sarah", doc.QuerySelector("main img")!.GetAttribute("alt"));
        Assert.Single(doc.QuerySelectorAll("main form button"));

        var response = await (await admin).SubmitAsync($"/admin/team/{id}/approve", "team-approve", []);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True((await AgentAsync("sarah-smith")).Approved);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateSiteClient().GetAsync("/our-team/sarah-smith")).StatusCode);

        var hide = await (await admin).SubmitAsync($"/admin/team/{id}/hide", "team-hide", []);
        Assert.Equal(HttpStatusCode.Redirect, hide.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/our-team/sarah-smith")).StatusCode);
        var index = await (await admin).GetDocAsync("/admin/team");
        Assert.Contains("Hidden", index.QuerySelector("main")!.TextContent);
    }

    [Fact]
    public async Task Editing_an_approved_agents_role_changes_the_public_page_and_clearing_her_portrait_is_refused()
    {
        await factory.ResetAgentsAsync();
        await factory.MakeAgentPublicAsync("karly-rodrigue");
        var id = await IdAsync("karly-rodrigue");
        var session = await admin;

        var ok = await session.SubmitAsync($"/admin/team/{id}", "team-edit", new() { ["Role"] = "Broker and Owner" });
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        Assert.Contains("Broker and Owner", (await factory.GetDocAsync("/our-team/karly-rodrigue")).QuerySelector(".tile__role")!.TextContent);
        Assert.True((await AgentAsync("karly-rodrigue")).Approved); // saving never changes approval

        var refused = await session.SubmitAsync($"/admin/team/{id}", "team-edit", new() { ["PhotoMediaId"] = "" });
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
        Assert.Contains("needs a card portrait", await refused.Content.ReadAsStringAsync());
        Assert.NotNull((await AgentAsync("karly-rodrigue")).PhotoMediaId);

        var blankName = await session.SubmitAsync($"/admin/team/{id}", "team-edit", new() { ["Name"] = "" });
        Assert.Equal(HttpStatusCode.OK, blankName.StatusCode);
    }

    [Fact]
    public async Task Phone_verified_cannot_be_saved_with_a_blank_phone_and_a_bad_email_is_refused()
    {
        await factory.ResetAgentsAsync();
        var id = await IdAsync("angela-fanguy");
        var response = await (await admin).SubmitAsync($"/admin/team/{id}", "team-edit", new() { ["Phone"] = "", ["PhoneVerified"] = "on", ["Email"] = "not-an-email" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = (await AdminSession.ParseAsync(response)).QuerySelector(".error-summary")!.TextContent;
        Assert.Contains("phone number before marking", text);
        Assert.Contains("email address such as", text);
    }

    [Fact]
    public async Task Deleting_a_card_portrait_hides_the_agent_and_a_portrait_in_use_cannot_become_stock_or_decorative()
    {
        await factory.ResetAgentsAsync();
        var portrait = await factory.MakeAgentPublicAsync("karly-rodrigue");
        var session = await admin;

        var toStock = await session.SubmitAsync($"/admin/media/{portrait.Id}", "media-edit", new() { ["Source"] = "Stock", ["Credit"] = "X", ["SourceUrl"] = "https://www.pexels.com/photo/1/" });
        Assert.Equal(HttpStatusCode.OK, toStock.StatusCode);
        Assert.Contains("portrait and she is approved", await toStock.Content.ReadAsStringAsync());
        var decorative = await session.SubmitAsync($"/admin/media/{portrait.Id}", "media-edit", new() { ["IsDecorative"] = "on" });
        Assert.Equal(HttpStatusCode.OK, decorative.StatusCode);
        var invalidFocus = await session.SubmitAsync($"/admin/media/{portrait.Id}", "media-edit", new() { ["FocusX"] = "30" });
        Assert.Equal(HttpStatusCode.OK, invalidFocus.StatusCode);
        Assert.Contains("focus positions", await invalidFocus.Content.ReadAsStringAsync());
        var focused = await session.SubmitAsync($"/admin/media/{portrait.Id}", "media-edit", new() { ["FocusX"] = "25", ["FocusY"] = "0" });
        Assert.Equal(HttpStatusCode.Redirect, focused.StatusCode);
        Assert.Contains("focal fx-25 fy-0", (await factory.GetDocAsync("/our-team")).QuerySelector("main .tile img")!.ClassName);

        var confirm = await session.GetDocAsync($"/admin/media/{portrait.Id}/delete");
        Assert.Contains("also hides her profile", confirm.QuerySelector("main")!.TextContent);
        var deleted = await session.SubmitAsync($"/admin/media/{portrait.Id}/delete", "media-delete", []);
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        var karly = await AgentAsync("karly-rodrigue");
        Assert.False(karly.Approved);
        Assert.Null(karly.PhotoMediaId);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/our-team/karly-rodrigue")).StatusCode);
    }

    [Fact]
    public async Task The_dashboard_gate_G5_is_open_until_Karly_is_public()
    {
        await factory.ResetAgentsAsync();
        var open = (await (await admin).GetDocAsync("/admin")).QuerySelectorAll(".checklist__item--open").Select(i => i.TextContent).ToList();
        Assert.Contains(open, t => t.Contains("G5:"));
        await factory.MakeAgentPublicAsync("karly-rodrigue");
        var doc = await (await admin).GetDocAsync("/admin");
        Assert.DoesNotContain(doc.QuerySelectorAll(".checklist__item--open"), i => i.TextContent.Contains("G5:"));
        Assert.Contains("1 public, 2 hidden", doc.QuerySelector("#team-heading")!.ParentElement!.TextContent);
    }
}
