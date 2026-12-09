using System.Net;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BeautifulDay.Tests;

public class SiteNoticeTests
{
    private static SiteSnapshot Snap(params (string Key, string Value)[] blocks) =>
        new(new SiteSettings(), new Dictionary<string, SitePage>(), blocks.ToDictionary(b => b.Key, b => b.Value), [], []);

    private const string Until = "2026-12-31T05:59:00Z";

    [Fact]
    public void Blank_text_or_a_missing_or_unreadable_expiry_gives_no_notice()
    {
        Assert.Null(SiteNotice.Read(Snap(("notice.until", Until))));
        Assert.Null(SiteNotice.Read(Snap(("notice.text", "  "), ("notice.until", Until))));
        Assert.Null(SiteNotice.Read(Snap(("notice.text", "Closed"))));
        Assert.Null(SiteNotice.Read(Snap(("notice.text", "Closed"), ("notice.until", ""))));
        Assert.Null(SiteNotice.Read(Snap(("notice.text", "Closed"), ("notice.until", "next week"))));
    }

    [Fact]
    public void A_stored_notice_is_read_with_its_expiry_as_utc_and_its_tone()
    {
        var notice = SiteNotice.Read(Snap(("notice.text", " Closed Monday. "), ("notice.until", Until), ("notice.tone", "storm")))!;
        Assert.Equal("Closed Monday.", notice.Text);
        Assert.True(notice.Storm);
        Assert.Equal(new DateTime(2026, 12, 31, 5, 59, 0, DateTimeKind.Utc), notice.UntilUtc);
        Assert.False(SiteNotice.Read(Snap(("notice.text", "x"), ("notice.until", Until), ("notice.tone", "anything")))!.Storm);
        Assert.False(SiteNotice.Read(Snap(("notice.text", "x"), ("notice.until", Until)))!.Storm);
    }

    [Theory]
    [InlineData("/contact", true, false)]
    [InlineData("https://example.org/closures", true, true)]
    [InlineData("//evil.example", false, false)]
    [InlineData("http://example.org", false, false)]
    [InlineData("javascript:alert(1)", false, false)]
    [InlineData("/a\\b", false, false)]
    [InlineData("/has space", false, false)]
    [InlineData("contact", false, false)]
    public void Each_link_shape_is_allowed_or_dropped_and_the_notice_still_reads(string url, bool allowed, bool external)
    {
        Assert.Equal(allowed, SiteNotice.IsAllowedLink(url));
        var notice = SiteNotice.Read(Snap(("notice.text", "Hello"), ("notice.until", Until), ("notice.link.url", url), ("notice.link.label", "More")))!;
        Assert.Equal(allowed, notice.HasLink);
        Assert.Equal(allowed ? url : null, notice.LinkUrl);
        Assert.Equal(allowed && external, notice.LinkIsExternal);
    }

    [Fact]
    public void A_link_needs_both_parts()
    {
        Assert.False(SiteNotice.Read(Snap(("notice.text", "Hello"), ("notice.until", Until), ("notice.link.url", "/contact")))!.HasLink);
        Assert.False(SiteNotice.Read(Snap(("notice.text", "Hello"), ("notice.until", Until), ("notice.link.label", "More")))!.HasLink);
    }

    [Fact]
    public void It_is_active_until_the_second_of_the_expiry()
    {
        var notice = SiteNotice.Read(Snap(("notice.text", "Hello"), ("notice.until", Until)))!;
        Assert.True(notice.IsActive(notice.UntilUtc.AddSeconds(-1)));
        Assert.False(notice.IsActive(notice.UntilUtc));
        Assert.False(notice.IsActive(notice.UntilUtc.AddSeconds(1)));
    }

    [Fact]
    public void Only_the_five_notice_blocks_are_admin_only() =>
        Assert.All(new[] { "notice.text", "notice.link.url", "notice.link.label", "notice.tone", "notice.until" }, k => Assert.True(SiteNotice.IsAdminOnlyKey(k)));

    [Fact]
    public void The_storm_texts_stay_editable_and_are_seeded()
    {
        Assert.False(SiteNotice.IsAdminOnlyKey("notice.storm.text"));
        var blocks = Seeder.LoadContent().Blocks;
        Assert.Equal("Getting ready for a storm?", blocks["notice.storm.text"]);
        Assert.Equal("Read our hurricane preparedness guide", blocks["notice.storm.link"]);
        Assert.DoesNotContain(blocks.Keys, k => SiteNotice.IsAdminOnlyKey(k));
    }
}

/// <summary>The site with a clock the tests move by hand.</summary>
public class NoticeSiteFactory : SiteFactory
{
    public TestClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(s => s.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock)));
    }

    /// <summary>Writes the five notice blocks (as the admin screen would) and invalidates the cache.</summary>
    public async Task SetNoticeAsync(string text, DateTimeOffset? until = null, string tone = "info", string url = "", string label = "")
    {
        var db = await Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        await using (db)
        {
            foreach (var (key, value) in new[]
            {
                ("notice.text", text), ("notice.tone", tone), ("notice.link.url", url), ("notice.link.label", label),
                ("notice.until", SiteNotice.FormatUntil((until ?? Clock.GetUtcNow().AddDays(1)).UtcDateTime)),
            })
            {
                var block = await db.ContentBlocks.FirstOrDefaultAsync(b => b.Key == key);
                if (block is null) db.ContentBlocks.Add(new ContentBlock { Key = key, Text = value });
                else block.Text = value;
            }
            await db.SaveChangesAsync();
        }
        Services.GetRequiredService<SiteContent>().Invalidate();
    }
}

public class NoticeBarTests(NoticeSiteFactory factory) : IClassFixture<NoticeSiteFactory>
{
    private static readonly string[] Paths = ["/", "/buy", "/contact", "/not-found", "/communities/houma"];

    private static IElement? Bar(IHtmlDocument doc) => doc.QuerySelector("aside[aria-label='Site notice']");

    [Fact]
    public async Task An_active_notice_appears_once_on_every_public_page_above_the_header_and_without_a_role()
    {
        await factory.SetNoticeAsync("Our office is closed Monday for the holiday.");
        foreach (var path in Paths)
        {
            var doc = await factory.GetDocAsync(path);
            var bars = doc.QuerySelectorAll("aside[aria-label='Site notice']");
            Assert.True(bars.Length == 1, path);
            Assert.Contains("closed Monday", bars[0].TextContent);
            Assert.False(bars[0].HasAttribute("role"), path);
            Assert.Null(bars[0].QuerySelector("[aria-live], [role]"));
            Assert.Equal(DocumentPositions.Preceding, doc.QuerySelector("header.site-header")!.CompareDocumentPosition(bars[0]) & DocumentPositions.Preceding);
            Assert.Equal("Skip to main content", doc.QuerySelector("body > a, body > :first-child")!.TextContent.Trim());
            Assert.Contains("notice-bar", bars[0].ClassName);
            Assert.Contains("surface-linen", bars[0].ClassName);
        }
    }

    [Fact]
    public async Task Nothing_shows_with_no_expiry_a_past_expiry_or_no_text()
    {
        await factory.SetNoticeAsync("Hello", factory.Clock.GetUtcNow().AddMinutes(-1));
        foreach (var path in Paths) Assert.Null(Bar(await factory.GetDocAsync(path)));
        await factory.SetNoticeAsync("", factory.Clock.GetUtcNow().AddDays(1));
        Assert.Null(Bar(await factory.GetDocAsync("/")));
        await factory.UpdateBlockAsync("notice.until", "");
        await factory.UpdateBlockAsync("notice.text", "Hello");
        Assert.Null(Bar(await factory.GetDocAsync("/")));
        await factory.UpdateBlockAsync("notice.until", "garbage");
        Assert.Null(Bar(await factory.GetDocAsync("/")));
    }

    [Fact]
    public async Task Advancing_the_clock_past_the_expiry_removes_it_without_touching_the_database_or_the_cache()
    {
        await factory.SetNoticeAsync("Hello", factory.Clock.GetUtcNow().AddMinutes(10));
        Assert.NotNull(Bar(await factory.GetDocAsync("/")));
        factory.Clock.Advance(TimeSpan.FromMinutes(9));
        Assert.NotNull(Bar(await factory.GetDocAsync("/")));
        factory.Clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Null(Bar(await factory.GetDocAsync("/")));
    }

    [Fact]
    public async Task The_text_is_encoded_a_link_to_an_unpublished_page_is_left_off_and_an_external_link_says_so()
    {
        await factory.SetNoticeAsync("Use <b>bold</b> & more", url: "/guides", label: "Read the guides");
        var doc = await factory.GetDocAsync("/");
        var bar = Bar(doc)!;
        Assert.Contains("<b>bold</b>", bar.TextContent);
        Assert.Null(bar.QuerySelector("b"));
        Assert.Null(bar.QuerySelector("a")); // the guides index is not public on a fresh database

        await factory.SetNoticeAsync("Closed", url: "/contact", label: "Contact us");
        var internalLink = Bar(await factory.GetDocAsync("/buy"))!.QuerySelector("a")!;
        Assert.Equal("/contact", internalLink.GetAttribute("href"));
        Assert.Equal("Contact us", internalLink.TextContent);
        Assert.Contains("Closed Contact us", Bar(await factory.GetDocAsync("/buy"))!.TextContent);

        await factory.SetNoticeAsync("Weather update", url: "https://example.org/closures", label: "County closures");
        var external = Bar(await factory.GetDocAsync("/"))!.QuerySelector("a")!;
        Assert.Equal("https://example.org/closures", external.GetAttribute("href"));
        Assert.Contains("external site", external.TextContent);
        Assert.Contains("County closures", external.TextContent);

        await factory.SetNoticeAsync("Bad link", url: "//evil.example", label: "Go");
        var bad = Bar(await factory.GetDocAsync("/"))!;
        Assert.Contains("Bad link", bad.TextContent);
        Assert.Null(bad.QuerySelector("a"));
    }

    [Fact]
    public async Task The_storm_tone_uses_the_ink_surface()
    {
        await factory.SetNoticeAsync("Storm", tone: "storm");
        var bar = Bar(await factory.GetDocAsync("/"))!;
        Assert.Contains("notice-bar--storm", bar.ClassName);
        Assert.Contains("surface-ink", bar.ClassName);
    }

    [Fact]
    public async Task No_admin_page_shows_the_notice()
    {
        await factory.SetNoticeAsync("Hello");
        var admin = await AdminSession.SignedInAsync(factory);
        foreach (var path in new[] { "/admin", "/admin/notice", "/admin/settings" })
            Assert.Null(Bar(await admin.GetDocAsync(path)));
        Assert.Null(Bar(await AdminSession.ParseAsync(await AdminSession.Anonymous(factory).GetAsync("/account/login"))));
    }
}

public class StormPointerTests(NoticeSiteFactory factory) : IClassFixture<NoticeSiteFactory>
{
    [Fact]
    public async Task The_pointer_needs_a_storm_notice_and_a_public_hurricane_guide_and_shows_on_home_only()
    {
        await GuideTestHelpers.SetAsync(factory, "hurricane-preparedness", false, "", "Candidate |");
        await factory.SetNoticeAsync("Storm coming", tone: "storm");
        var withoutGuide = await factory.GetDocAsync("/");
        Assert.NotNull(withoutGuide.QuerySelector("aside[aria-label='Site notice']"));
        Assert.Null(withoutGuide.QuerySelector(".storm-pointer"));

        await GuideTestHelpers.SetAsync(factory, "hurricane-preparedness", true);
        var home = await factory.GetDocAsync("/");
        var pointer = home.QuerySelector("main .storm-pointer")!;
        Assert.Equal("Storm preparation", pointer.GetAttribute("aria-label"));
        Assert.Contains("Getting ready for a storm?", pointer.TextContent);
        Assert.Equal("/guides/hurricane-preparedness", pointer.QuerySelector("a")!.GetAttribute("href"));
        Assert.Contains("Read our hurricane preparedness guide", pointer.QuerySelector("a")!.TextContent);
        Assert.Null(pointer.QuerySelector("a")!.GetAttribute("target"));
        foreach (var path in new[] { "/buy", "/contact", "/communities/houma" })
            Assert.Null((await factory.GetDocAsync(path)).QuerySelector(".storm-pointer"));

        await factory.SetNoticeAsync("General", tone: "info");
        Assert.Null((await factory.GetDocAsync("/")).QuerySelector(".storm-pointer"));

        await factory.SetNoticeAsync("Storm coming", tone: "storm", until: factory.Clock.GetUtcNow().AddMinutes(5));
        factory.Clock.Advance(TimeSpan.FromMinutes(6));
        Assert.Null((await factory.GetDocAsync("/")).QuerySelector(".storm-pointer"));
        await GuideTestHelpers.SetAsync(factory, "hurricane-preparedness", false, "", "Candidate |");
    }

    [Fact]
    public async Task The_pointer_sits_directly_under_the_hero_before_the_trust_strip()
    {
        await GuideTestHelpers.SetAsync(factory, "hurricane-preparedness", true);
        await factory.SetNoticeAsync("Storm coming", tone: "storm");
        var children = (await factory.GetDocAsync("/")).QuerySelector("main")!.Children.ToList();
        var hero = children.FindIndex(e => e.ClassList.Contains("hero"));
        var quick = children.FindIndex(e => e.ClassList.Contains("quick-links"));
        var pointer = children.FindIndex(e => e.ClassList.Contains("storm-pointer"));
        var trust = children.FindIndex(e => e.ClassList.Contains("trust-strip"));
        Assert.True(hero >= 0 && quick == hero + 1 && pointer == quick + 1 && trust == pointer + 1, $"hero {hero}, quick {quick}, pointer {pointer}, trust {trust}"); // S12b: hero, quick links, pointer, trust strip
        await GuideTestHelpers.SetAsync(factory, "hurricane-preparedness", false, "", "Candidate |");
    }

    [Fact]
    public async Task A_blank_storm_text_removes_the_pointer_only()
    {
        await GuideTestHelpers.SetAsync(factory, "hurricane-preparedness", true);
        await factory.SetNoticeAsync("Storm coming", tone: "storm");
        await factory.UpdateBlockAsync("notice.storm.link", "");
        var doc = await factory.GetDocAsync("/");
        Assert.Null(doc.QuerySelector(".storm-pointer"));
        Assert.NotNull(doc.QuerySelector("aside[aria-label='Site notice']"));
        await factory.UpdateBlockAsync("notice.storm.link", "Read our hurricane preparedness guide");
        await GuideTestHelpers.SetAsync(factory, "hurricane-preparedness", false, "", "Candidate |");
    }
}

public class NoticeAdminTests(NoticeSiteFactory factory) : IClassFixture<NoticeSiteFactory>
{
    private readonly Task<AdminSession> admin = AdminSession.SignedInAsync(factory);

    private async Task<HttpResponseMessage> SaveAsync(string text, string date, string time = "17:00", string tone = "info", string url = "", string label = "") =>
        await (await admin).SubmitAsync("/admin/notice", "notice-save", new() { ["Text"] = text, ["Tone"] = tone, ["UntilDate"] = date, ["UntilTime"] = time, ["LinkUrl"] = url, ["LinkLabel"] = label });

    private async Task<string?> BlockAsync(string key)
    {
        await using var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        return (await db.ContentBlocks.AsNoTracking().FirstOrDefaultAsync(b => b.Key == key))?.Text;
    }

    [Fact]
    public async Task Saving_stores_the_five_blocks_with_the_expiry_in_utc_for_winter_and_summer()
    {
        factory.Clock.Set(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        var winter = await SaveAsync("Closed Monday.\nSee you Tuesday.", "2026-12-10", "17:00", "storm", "/contact", "Contact us");
        Assert.Equal(HttpStatusCode.Redirect, winter.StatusCode);
        Assert.Equal("Closed Monday. See you Tuesday.", await BlockAsync("notice.text"));
        Assert.Equal("2026-12-10T23:00:00Z", await BlockAsync("notice.until"));
        Assert.Equal("storm", await BlockAsync("notice.tone"));
        Assert.Equal("/contact", await BlockAsync("notice.link.url"));
        Assert.Equal("Contact us", await BlockAsync("notice.link.label"));

        factory.Clock.Set(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));
        await SaveAsync("Summer hours", "2026-06-10", "17:00");
        Assert.Equal("2026-06-10T22:00:00Z", await BlockAsync("notice.until"));
        Assert.Equal("info", await BlockAsync("notice.tone"));
    }

    [Fact]
    public async Task The_form_shows_the_stored_expiry_back_in_central_time_and_the_status_line()
    {
        factory.Clock.Set(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        await SaveAsync("Closed", "2026-12-10", "17:00");
        var page = await (await admin).GetDocAsync("/admin/notice");
        Assert.Equal("2026-12-10", ((IHtmlInputElement)page.QuerySelector("#UntilDate")!).Value);
        Assert.Equal("17:00", ((IHtmlInputElement)page.QuerySelector("#UntilTime")!).Value);
        Assert.Equal("date", page.QuerySelector("#UntilDate")!.GetAttribute("type"));
        Assert.Equal("time", page.QuerySelector("#UntilTime")!.GetAttribute("type"));
        Assert.Equal("A notice is showing now, until Thursday, December 10, 2026 at 5:00 PM Central.", page.QuerySelector("#notice-status")!.TextContent.Trim());
        // The sign-in cookie is checked against the same clock, so expire a short notice rather than jumping weeks ahead.
        await SaveAsync("Short", "2026-12-01", "06:30");
        factory.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal("A notice is saved but it expired on Tuesday, December 1, 2026 at 6:30 AM Central.", (await (await admin).GetDocAsync("/admin/notice")).QuerySelector("#notice-status")!.TextContent.Trim());
    }

    [Fact]
    public async Task A_past_time_more_than_sixty_days_ahead_or_a_missing_field_is_refused()
    {
        factory.Clock.Set(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        await SaveAsync("Keep me", "2026-12-20");
        var past = await SaveAsync("Past", "2026-11-30");
        Assert.Equal(HttpStatusCode.OK, past.StatusCode);
        Assert.Contains("Choose a time in the future.", await past.Content.ReadAsStringAsync());
        var far = await SaveAsync("Far", "2027-02-15");
        Assert.Equal(HttpStatusCode.OK, far.StatusCode);
        Assert.Contains("Choose a time within the next 60 days.", await far.Content.ReadAsStringAsync());
        Assert.Contains("Choose the last day", await (await SaveAsync("No date", "")).Content.ReadAsStringAsync());
        Assert.Contains("Enter the notice text.", await (await SaveAsync("", "2026-12-20")).Content.ReadAsStringAsync());
        Assert.Equal("Keep me", await BlockAsync("notice.text"));
    }

    [Fact]
    public async Task The_link_needs_both_parts_and_an_allowed_address()
    {
        factory.Clock.Set(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        var noLabel = await SaveAsync("Text", "2026-12-20", url: "/contact");
        Assert.Contains("Enter both the link address and the link text, or neither.", await noLabel.Content.ReadAsStringAsync());
        var noUrl = await SaveAsync("Text", "2026-12-20", label: "Contact us");
        Assert.Contains("Enter both the link address and the link text, or neither.", await noUrl.Content.ReadAsStringAsync());
        var bad = await SaveAsync("Text", "2026-12-20", url: "http://example.org", label: "Go");
        Assert.Contains("Enter a page on this site such as /contact, or an address that starts with https://.", await bad.Content.ReadAsStringAsync());
        var kept = await AdminSession.ParseAsync(bad);
        Assert.Equal("http://example.org", ((IHtmlInputElement)kept.QuerySelector("#LinkUrl")!).Value);
        Assert.Equal("true", kept.QuerySelector("#LinkUrl")!.GetAttribute("aria-invalid"));
    }

    [Fact]
    public async Task Remove_notice_now_hides_it_and_keeps_the_other_fields()
    {
        factory.Clock.Set(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        await SaveAsync("Closed", "2026-12-10", "17:00", "storm", "/contact", "Contact us");
        Assert.NotNull((await factory.GetDocAsync("/")).QuerySelector("aside[aria-label='Site notice']"));
        var response = await (await admin).SubmitAsync("/admin/notice", "notice-remove", new());
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Null((await factory.GetDocAsync("/")).QuerySelector("aside[aria-label='Site notice']"));
        Assert.Equal("", await BlockAsync("notice.text"));
        Assert.Equal("2026-12-10T23:00:00Z", await BlockAsync("notice.until"));
        Assert.Equal("storm", await BlockAsync("notice.tone"));
        Assert.Equal("/contact", await BlockAsync("notice.link.url"));
        Assert.Equal("No notice is showing.", (await (await admin).GetDocAsync("/admin/notice")).QuerySelector("#notice-status")!.TextContent.Trim());
    }

    [Fact]
    public async Task The_generic_content_screen_hides_the_five_keys_but_keeps_the_storm_texts()
    {
        factory.Clock.Set(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        await SaveAsync("Closed", "2026-12-10");
        var groups = await (await admin).GetDocAsync("/admin/content");
        var notice = groups.QuerySelectorAll(".group-list li").Single(li => li.GetAttribute("data-group") == "notice");
        Assert.Contains("2 items", notice.TextContent);
        var edit = await (await admin).GetDocAsync("/admin/content/notice");
        var hints = edit.QuerySelectorAll("label").Select(h => h.TextContent.Trim()).ToList();
        Assert.Contains("Storm banner – Message", hints);
        Assert.Contains("Storm banner – Link wording", hints);
        Assert.Equal(2, hints.Count(h => h.StartsWith("Storm banner")));
    }

    [Fact]
    public async Task The_nav_and_the_dashboard_point_to_the_screen()
    {
        factory.Clock.Set(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        await SaveAsync("Closed", "2026-12-10");
        var dashboard = await (await admin).GetDocAsync("/admin");
        Assert.Contains(dashboard.QuerySelectorAll("header.admin-header a"), a => a.GetAttribute("href") == "/admin/notice" && a.TextContent == "Notice");
        var panel = dashboard.QuerySelector("section[aria-labelledby='notice-heading']")!;
        Assert.Contains("A notice is showing now", panel.TextContent);
        Assert.Equal("/admin/notice", panel.QuerySelector("a")!.GetAttribute("href"));
    }
}
