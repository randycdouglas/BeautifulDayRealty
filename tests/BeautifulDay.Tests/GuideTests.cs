using System.Net;
using System.Text.RegularExpressions;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

public class GuideUnitTests
{
    private static Guide Make(string? title = "T", string? body = "B", string? author = "A", DateOnly? reviewed = null, IReadOnlyList<GuideSource>? sources = null, bool published = true) =>
        new("jobs", title, "S", body, author, reviewed ?? new DateOnly(2026, 12, 8), sources ?? [new GuideSource("Label", "https://example.org/")], new SitePage { Key = "guide-jobs", Published = published });

    [Fact]
    public void The_catalog_is_fixed_in_the_specs_order()
    {
        Assert.Equal(["flood-zones-insurance", "hurricane-preparedness", "waterfront-living", "schools", "jobs", "culture-food"], GuideCatalog.Slugs);
        Assert.True(GuideCatalog.IsKnown("jobs"));
        Assert.False(GuideCatalog.IsKnown("nope"));
        Assert.Equal("guide-schools", GuideCatalog.PageKey("schools"));
    }

    [Fact]
    public void ParseSources_splits_at_the_last_pipe_trims_and_skips_blank_lines()
    {
        var parsed = GuideText.ParseSources("  FEMA | Maps  |  https://msc.fema.gov/  \n\n   \nNo address\nBlank address |\r\nSpaced   |   https://a.example/x ");
        Assert.Equal(
            [new GuideSource("FEMA | Maps", "https://msc.fema.gov/"), new GuideSource("No address", ""), new GuideSource("Blank address", ""), new GuideSource("Spaced", "https://a.example/x")],
            parsed);
        Assert.Empty(GuideText.ParseSources(null));
        Assert.Empty(GuideText.ParseSources(" \n "));
    }

    [Fact]
    public void WriteSources_round_trips()
    {
        var sources = new[] { new GuideSource("A | B", "https://a.example/"), new GuideSource("No address", "") };
        var text = GuideText.WriteSources(sources);
        Assert.Equal("A | B | https://a.example/\nNo address |", text);
        Assert.Equal(sources, GuideText.ParseSources(text));
    }

    [Fact]
    public void ReviewedLabel_names_the_month_and_year_in_american_english() => Assert.Equal("Reviewed December 2026", GuideText.ReviewedLabel(new DateOnly(2026, 12, 8)));

    [Fact]
    public void A_complete_published_guide_has_no_problems_and_is_public()
    {
        var guide = Make();
        Assert.Empty(guide.Problems());
        Assert.True(guide.IsPublic);
        Assert.False(Make(published: false).IsPublic);
        Assert.Equal("/guides/jobs", guide.Path);
    }

    [Fact]
    public void Each_problem_has_its_message()
    {
        Assert.Equal(["The title is blank."], Make(title: " ").Problems());
        Assert.Equal(["The article text is blank."], Make(body: null).Problems());
        Assert.Equal(["The author is blank."], Make(author: "").Problems());
        Assert.Equal(["There is no source."], Make(sources: []).Problems());
        Assert.Equal(["The source \"Name\" has no address."], Make(sources: [new GuideSource("Name", "")]).Problems());
        Assert.Equal(["The address of \"Name\" must start with https://."], Make(sources: [new GuideSource("Name", "http://example.org/")]).Problems());
        Assert.Equal(["The address of \"Name\" must start with https://."], Make(sources: [new GuideSource("Name", "javascript:alert(1)")]).Problems());
        Assert.Equal(["The reviewed date is in the future."], Make(reviewed: DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30)).Problems());
        var undated = new Guide("jobs", "T", "S", "B", "A", null, [new GuideSource("L", "https://example.org/")], new SitePage { Published = true });
        Assert.Equal(["The reviewed date is missing or not a date."], undated.Problems());
    }

    [Fact]
    public void The_banned_phrases_added_for_guides_are_found()
    {
        foreach (var phrase in new[] { "guaranteed", "will not flood", "flood-proof", "risk-free", "cheapest", "lowest premium", "best school", "#1" })
            Assert.Contains(phrase, CopyRules.Find($"This is {phrase} here."));
    }
}

public class GuideSeedTests : IDisposable
{
    private readonly TestDatabase database = new();
    public void Dispose() => database.Dispose();

    [Fact]
    public async Task A_fresh_database_has_six_unpublished_guides_each_with_its_copy_and_no_reviewed_date()
    {
        await using var db = database.Open();
        await Seeder.SeedAsync(db, "");
        var pages = await db.SitePages.AsNoTracking().Where(p => p.Key.StartsWith("guide-")).OrderBy(p => p.Id).ToListAsync();
        Assert.Equal(GuideCatalog.Slugs.Select(GuideCatalog.PageKey), pages.Select(p => p.Key));
        Assert.All(pages, p => Assert.False(p.Published));
        Assert.Equal("Flood zones and insurance in South Louisiana | Beautiful Day Realty", pages[0].Title);
        var blocks = await db.ContentBlocks.AsNoTracking().ToDictionaryAsync(b => b.Key, b => b.Text);
        foreach (var key in new[] { "guides.1.headline", "guides.1.body", "guides.2.headline", "guides.2.body", "guide.notice", "guide.2.headline", "guide.3.headline", "guide.related.headline", "guide.cta.headline", "guide.cta.body" })
            Assert.True(blocks.ContainsKey(key) && blocks[key].Length > 0, key);
        foreach (var slug in GuideCatalog.Slugs)
        {
            var key = GuideCatalog.PageKey(slug);
            foreach (var suffix in new[] { ".1.headline", ".1.body", ".2.body", ".author" }) Assert.True(blocks.ContainsKey(key + suffix) && blocks[key + suffix].Length > 0, key + suffix);
            Assert.Equal("Beautiful Day Realty", blocks[key + ".author"]);
            Assert.True(GuideText.ParseSources(blocks[key + ".sources"]).Count >= 2, key);
            Assert.True(!blocks.TryGetValue(key + ".reviewed", out var reviewed) || reviewed.Length == 0, key + ".reviewed");
        }
    }

    [Fact]
    public async Task Reseeding_changes_nothing_and_keeps_an_edited_body_and_a_published_flag()
    {
        await using (var db = database.Open())
        {
            await Seeder.SeedAsync(db, "");
            (await db.ContentBlocks.SingleAsync(b => b.Key == "guide-jobs.2.body")).Text = "Our own words";
            (await db.SitePages.SingleAsync(p => p.Key == "guide-jobs")).Published = true;
            await db.SaveChangesAsync();
        }
        await using var again = database.Open();
        var before = await again.ContentBlocks.CountAsync();
        await Seeder.SeedAsync(again, "");
        Assert.Equal(before, await again.ContentBlocks.CountAsync());
        Assert.Equal("Our own words", (await again.ContentBlocks.AsNoTracking().SingleAsync(b => b.Key == "guide-jobs.2.body")).Text);
        Assert.True((await again.SitePages.AsNoTracking().SingleAsync(p => p.Key == "guide-jobs")).Published);
    }

    [Fact]
    public void The_seeded_copy_follows_the_content_rules()
    {
        var blocks = Seeder.LoadContent().Blocks;
        foreach (var slug in GuideCatalog.Slugs)
        {
            var key = GuideCatalog.PageKey(slug);
            foreach (var suffix in new[] { ".1.headline", ".1.body", ".2.body" })
            {
                var text = blocks[key + suffix];
                var where = key + suffix;
                Assert.True(CopyRules.Find(text).Count == 0, $"{where}: {string.Join(", ", CopyRules.Find(text))}");
                Assert.DoesNotContain('%', text);
                Assert.False(Regex.IsMatch(text, @"\$\s?\d"), where);
                Assert.False(Regex.IsMatch(text, @"\d{3,}"), where + " has a long number");
                foreach (var word in new[] { "guarantee", "never floods", "will not flood", "safest", "best school", "ranked", "rating" })
                    Assert.False(Regex.IsMatch(text, @"(?<![\p{L}])" + word + @"(?![\p{L}])", RegexOptions.IgnoreCase), $"{where}: {word}");
            }
        }
        Assert.Contains("not legal, insurance, financial or engineering advice", blocks["guide.notice"]);
    }

    [Fact]
    public void No_seeded_source_uses_http_and_every_address_is_https_or_blank()
    {
        foreach (var (key, text) in Seeder.LoadContent().Blocks.Where(b => b.Key.StartsWith("guide-") && b.Key.EndsWith(".sources")))
            foreach (var source in GuideText.ParseSources(text))
                Assert.True(source.Url.Length == 0 || source.Url.StartsWith("https://", StringComparison.Ordinal), $"{key}: {source.Url}");
    }
}

/// <summary>Public pages for the guides, with the published flags and sources changed per test.</summary>
public static class GuideTestHelpers
{
    public static async Task SetAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory, string slug, bool published, string? reviewed = "2026-12-08", string? sources = null)
    {
        var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        await using (db)
        {
            var key = GuideCatalog.PageKey(slug);
            (await db.SitePages.SingleAsync(p => p.Key == key)).Published = published;
            async Task Upsert(string suffix, string text)
            {
                var block = await db.ContentBlocks.FirstOrDefaultAsync(b => b.Key == key + suffix);
                if (block is null) db.ContentBlocks.Add(new ContentBlock { Key = key + suffix, Text = text });
                else block.Text = text;
            }
            await Upsert(".reviewed", reviewed ?? "");
            await Upsert(".sources", sources ?? $"First source | https://example.org/{slug}\nSecond source | https://example.com/{slug}");
            await db.SaveChangesAsync();
        }
        factory.Services.GetRequiredService<SiteContent>().Invalidate();
    }

    public static async Task ResetAsync(SiteFactory factory)
    {
        foreach (var slug in GuideCatalog.Slugs) await GuideTestHelpers.SetAsync(factory, slug, false, "", "Candidate |");
        await factory.UpdatePageAsync("guides", p => { p.Published = true; p.HeroMediaId = null; });
    }

}

public class GuidePublicTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private static string Norm(string s) => Regex.Replace(s, @"\s+", " ").Trim();

    private static readonly string[] PublicPaths = ["/", "/buy", "/sell", "/relocate", "/rentals", "/contact", "/communities", "/communities/houma", "/our-team", "/thanks/contact", "/privacy", "/accessibility"];

    [Fact]
    public async Task A_fresh_database_shows_nothing_about_guides_anywhere()
    {
        await GuideTestHelpers.ResetAsync(factory);
        var client = factory.CreateSiteClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/guides")).StatusCode);
        foreach (var slug in GuideCatalog.Slugs) Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/guides/" + slug)).StatusCode);
        var titles = Seeder.LoadContent().Blocks.Where(b => b.Key.StartsWith("guide-") && b.Key.EndsWith(".1.headline")).Select(b => b.Value).ToList();
        var summaries = Seeder.LoadContent().Blocks.Where(b => b.Key.StartsWith("guide-") && b.Key.EndsWith(".1.body")).Select(b => b.Value).ToList();
        foreach (var path in PublicPaths)
        {
            var html = await (await client.GetAsync(path)).Content.ReadAsStringAsync();
            Assert.DoesNotContain("Read Our Guides", html);
            Assert.DoesNotContain("href=\"/guides", html);
            Assert.DoesNotContain("Good to know", html);
            foreach (var text in titles.Concat(summaries)) Assert.DoesNotContain(text, html);
        }
        var home = await factory.GetDocAsync("/");
        Assert.DoesNotContain(home.QuerySelectorAll("footer a"), a => a.TextContent.Trim() == "Guides");
        Assert.Empty(home.QuerySelectorAll("a[href^='/guides']"));
        foreach (var href in home.QuerySelectorAll("a[href]").Select(a => a.GetAttribute("href")!).Where(h => h.StartsWith('/') && !h.StartsWith("//")).Distinct())
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(href)).StatusCode);
    }

    [Fact]
    public async Task A_published_guide_that_fails_a_check_is_still_404_and_unlinked()
    {
        await GuideTestHelpers.ResetAsync(factory);
        await GuideTestHelpers.SetAsync(factory, "jobs", true, reviewed: "");
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/guides/jobs")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/guides")).StatusCode);
        await GuideTestHelpers.SetAsync(factory, "jobs", true, sources: "Only | http://example.org/");
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/guides/jobs")).StatusCode);
        Assert.DoesNotContain("href=\"/guides", await (await factory.CreateSiteClient().GetAsync("/")).Content.ReadAsStringAsync());
        await GuideTestHelpers.ResetAsync(factory);
    }

    [Fact]
    public async Task Publishing_needs_the_reviewed_date_and_an_https_address_on_every_source()
    {
        await GuideTestHelpers.ResetAsync(factory);
        var client = factory.CreateSiteClient();
        await GuideTestHelpers.SetAsync(factory, "schools", true, reviewed: "", sources: "A | https://example.org/");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/guides/schools")).StatusCode);
        await GuideTestHelpers.SetAsync(factory, "schools", true, sources: "A | https://example.org/");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/guides/schools")).StatusCode);
        await GuideTestHelpers.SetAsync(factory, "schools", true, sources: "A | https://example.org/\nB |");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/guides/schools")).StatusCode);
        await GuideTestHelpers.SetAsync(factory, "schools", false);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/guides/schools")).StatusCode);
        await GuideTestHelpers.ResetAsync(factory);
    }

    [Fact]
    public async Task A_public_guide_page_has_the_title_byline_notice_body_sources_related_and_closing_band()
    {
        await GuideTestHelpers.ResetAsync(factory);
        await GuideTestHelpers.SetAsync(factory, "flood-zones-insurance", true);
        await GuideTestHelpers.SetAsync(factory, "hurricane-preparedness", true);
        await GuideTestHelpers.SetAsync(factory, "schools", true);
        var doc = await factory.GetDocAsync("/guides/flood-zones-insurance");
        Assert.Single(doc.QuerySelectorAll("h1"));
        Assert.Equal("Flood zones and insurance in South Louisiana", doc.QuerySelector("h1")!.TextContent.Trim());
        Assert.Contains("Flood zones and insurance in South Louisiana | Beautiful Day Realty", doc.Title);
        Assert.Equal(["Guides", "Flood zones and insurance in South Louisiana"], doc.QuerySelectorAll("nav.breadcrumbs li").Skip(1).Select(l => l.TextContent.Trim()));
        var meta = doc.QuerySelector("article .guide__meta")!;
        Assert.Equal("By Beautiful Day Realty · Reviewed December 2026", Norm(meta.TextContent));
        Assert.Equal("2026-12-08", meta.QuerySelector("time")!.GetAttribute("datetime"));
        Assert.Contains("not legal, insurance, financial or engineering advice", doc.QuerySelector("article .guide__notice")!.TextContent);
        Assert.Equal("What to know", doc.QuerySelector("article .guide__body h2")!.TextContent.Trim());
        Assert.True(doc.QuerySelectorAll("article .guide__body h3").Length >= 4);
        Assert.Empty(doc.QuerySelectorAll("article .guide__body h2").Skip(1));
        var links = doc.QuerySelectorAll("article .guide__sources ul.resource-links a").ToList();
        Assert.Equal(2, links.Count);
        Assert.All(links, a =>
        {
            Assert.Contains("noopener", a.GetAttribute("rel"));
            Assert.Contains("external site", a.QuerySelector(".visually-hidden")!.TextContent);
        });
        Assert.Contains("First source, external site", links[0].TextContent);
        Assert.Equal("Where to learn more", doc.QuerySelector("article .guide__sources h2")!.TextContent.Trim());
        var related = doc.QuerySelectorAll("section.guide__related ul li a").ToList();
        Assert.Equal(["/guides/hurricane-preparedness", "/guides/schools"], related.Select(a => a.GetAttribute("href")));
        Assert.DoesNotContain(related, a => a.GetAttribute("href") == "/guides/flood-zones-insurance");
        Assert.Contains(doc.QuerySelectorAll("main .closing-band a.button"), a => a.GetAttribute("href") == "/contact");
        Assert.Empty(doc.QuerySelectorAll("[style]"));
        await GuideTestHelpers.ResetAsync(factory);
    }

    [Fact]
    public async Task A_lone_public_guide_has_no_related_section()
    {
        await GuideTestHelpers.ResetAsync(factory);
        await GuideTestHelpers.SetAsync(factory, "jobs", true);
        var doc = await factory.GetDocAsync("/guides/jobs");
        Assert.Empty(doc.QuerySelectorAll("section.guide__related"));
        await GuideTestHelpers.ResetAsync(factory);
    }

    [Fact]
    public async Task Related_guides_wrap_around_in_catalog_order_up_to_three()
    {
        await GuideTestHelpers.ResetAsync(factory);
        foreach (var slug in GuideCatalog.Slugs) await GuideTestHelpers.SetAsync(factory, slug, true);
        var doc = await factory.GetDocAsync("/guides/jobs");
        Assert.Equal(["/guides/culture-food", "/guides/flood-zones-insurance", "/guides/hurricane-preparedness"], doc.QuerySelectorAll("section.guide__related li a").Select(a => a.GetAttribute("href")));
        await GuideTestHelpers.ResetAsync(factory);
    }

    [Fact]
    public async Task The_index_lists_only_public_guides_and_the_nav_footer_and_links_appear()
    {
        await GuideTestHelpers.ResetAsync(factory);
        await GuideTestHelpers.SetAsync(factory, "schools", true);
        await GuideTestHelpers.SetAsync(factory, "jobs", true);
        var client = factory.CreateSiteClient();
        var doc = await factory.GetDocAsync("/guides");
        Assert.Equal("Local knowledge worth sharing.", Norm(doc.QuerySelector("h1")!.TextContent));
        var tiles = doc.QuerySelectorAll("main ul.tile-grid li.tile--text").ToList();
        Assert.Equal(["Finding school information in Terrebonne and Lafourche", "Working in South Louisiana"], tiles.Select(t => t.QuerySelector("h3")!.TextContent.Trim()));
        Assert.All(tiles, t => Assert.Contains("Read the guide", t.QuerySelector("a")!.TextContent));
        Assert.Contains("Working in South Louisiana", tiles[1].QuerySelector("a .visually-hidden")!.TextContent);
        Assert.Empty(doc.QuerySelectorAll("main img"));
        Assert.Contains(doc.QuerySelectorAll("main .closing-band a.button"), a => a.GetAttribute("href") == "/contact");

        var home = await factory.GetDocAsync("/");
        Assert.Contains(home.QuerySelectorAll("footer a"), a => a.TextContent.Trim() == "Guides" && a.GetAttribute("href") == "/guides");
        Assert.Contains(home.QuerySelectorAll("header a"), a => a.TextContent.Trim() == "Explore" && a.GetAttribute("href") == "/communities"); // communities win while public
        var section = home.QuerySelectorAll("main > section").Single(s => s.QuerySelector("li a[href^='/guides/']") is not null);
        Assert.Equal(["/guides/schools", "/guides/jobs"], section.QuerySelectorAll("li a").Select(a => a.GetAttribute("href")));
        Assert.Equal("Good to know before you move.", Norm(section.QuerySelector("h2")!.TextContent));
        Assert.DoesNotContain(section.QuerySelectorAll("a"), a => a.TextContent.Contains("All guides"));
        foreach (var path in new[] { "/buy", "/communities/houma", "/thanks/contact" })
        {
            var page = await factory.GetDocAsync(path);
            Assert.Contains(page.QuerySelectorAll("main a"), a => a.GetAttribute("href") == "/guides" && a.TextContent.Contains("Read Our Guides"));
        }
        foreach (var href in home.QuerySelectorAll("a[href]").Select(a => a.GetAttribute("href")!).Where(h => h.StartsWith('/') && !h.StartsWith("//")).Distinct())
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(href)).StatusCode);
        await GuideTestHelpers.ResetAsync(factory);
    }

    [Fact]
    public async Task Home_shows_at_most_three_guides_in_catalog_order_and_All_guides_only_beyond_three()
    {
        await GuideTestHelpers.ResetAsync(factory);
        foreach (var slug in GuideCatalog.Slugs.Take(4)) await GuideTestHelpers.SetAsync(factory, slug, true);
        var home = await factory.GetDocAsync("/");
        var section = home.QuerySelectorAll("main > section").Single(s => s.QuerySelector("li a[href^='/guides/']") is not null);
        Assert.Equal(["/guides/flood-zones-insurance", "/guides/hurricane-preparedness", "/guides/waterfront-living"], section.QuerySelectorAll("li a").Select(a => a.GetAttribute("href")));
        Assert.Contains(section.QuerySelectorAll("a"), a => a.GetAttribute("href") == "/guides" && a.TextContent.Contains("All guides"));
        await GuideTestHelpers.ResetAsync(factory);
    }

    [Fact]
    public async Task Explore_points_at_guides_when_no_community_is_public()
    {
        await GuideTestHelpers.ResetAsync(factory);
        await GuideTestHelpers.SetAsync(factory, "jobs", true);
        foreach (var slug in new[] { "houma", "bayou-cane", "thibodaux" }) await factory.UpdatePageAsync("community-" + slug, p => p.Published = false);
        try
        {
            var home = await factory.GetDocAsync("/");
            Assert.Contains(home.QuerySelectorAll("header a"), a => a.TextContent.Trim() == "Explore" && a.GetAttribute("href") == "/guides");
        }
        finally
        {
            foreach (var slug in new[] { "houma", "bayou-cane", "thibodaux" }) await factory.UpdatePageAsync("community-" + slug, p => p.Published = true);
            await GuideTestHelpers.ResetAsync(factory);
        }
    }

    [Fact]
    public async Task The_index_description_is_generic_until_all_six_are_public()
    {
        await GuideTestHelpers.ResetAsync(factory);
        await GuideTestHelpers.SetAsync(factory, "jobs", true);
        var doc = await factory.GetDocAsync("/guides");
        Assert.Equal(GuideText.GenericIndexDescription, doc.QuerySelector("meta[name=description]")!.GetAttribute("content"));
        foreach (var slug in GuideCatalog.Slugs) await GuideTestHelpers.SetAsync(factory, slug, true);
        var all = await factory.GetDocAsync("/guides");
        Assert.Contains("flood insurance, hurricane preparation", all.QuerySelector("meta[name=description]")!.GetAttribute("content"));
        await GuideTestHelpers.ResetAsync(factory);
    }

    [Fact]
    public async Task Unpublishing_returns_the_page_to_404_and_removes_every_link()
    {
        await GuideTestHelpers.ResetAsync(factory);
        await GuideTestHelpers.SetAsync(factory, "jobs", true);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateSiteClient().GetAsync("/guides/jobs")).StatusCode);
        await GuideTestHelpers.SetAsync(factory, "jobs", false);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/guides/jobs")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/guides")).StatusCode);
        Assert.Empty((await factory.GetDocAsync("/")).QuerySelectorAll("a[href^='/guides']"));
    }

    [Fact]
    public async Task A_guide_with_a_hero_photograph_uses_the_photographic_intro()
    {
        await GuideTestHelpers.ResetAsync(factory);
        await GuideTestHelpers.SetAsync(factory, "jobs", true);
        var photo = await factory.AddPortraitAsync(MediaSource.OwnerSupplied, "A shrimp boat at dawn");
        await factory.UpdatePageAsync("guide-jobs", p => p.HeroMediaId = photo.Id);
        var doc = await factory.GetDocAsync("/guides/jobs");
        Assert.NotNull(doc.QuerySelector("article section.hero--photo"));
        Assert.Single(doc.QuerySelectorAll("h1"));
        Assert.NotNull(doc.QuerySelector("article .guide__body .guide__meta"));
        await factory.UpdatePageAsync("guide-jobs", p => p.HeroMediaId = null);
        await GuideTestHelpers.ResetAsync(factory);
    }
}

public class GuideGuardTests
{
    [Fact]
    public void The_print_stylesheet_shows_source_addresses_and_hides_the_chrome()
    {
        var css = File.ReadAllText(RepoRoot.Combine("src", "BeautifulDay.Web", "wwwroot", "css", "site.css"));
        var print = css[css.LastIndexOf("@media print", StringComparison.Ordinal)..];
        Assert.Contains(".guide__sources a::after", print);
        Assert.Contains("attr(href)", print);
        Assert.Contains(".guide__related", print);
        Assert.Contains(".closing-band", print);
        Assert.Contains("break-after: avoid", print);
    }
}
