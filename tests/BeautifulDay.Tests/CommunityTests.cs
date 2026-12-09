using System.Net;
using System.Text.RegularExpressions;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Components.Shared;
using BeautifulDay.Web.Data;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BeautifulDay.Tests;

public class CommunityUnitTests
{
    private static SitePage Page(bool published = true, Media? hero = null, Media? card = null) =>
        new() { Key = "community-houma", Published = published, HeroMedia = hero, CardMedia = card };

    private static Media Photo(MediaSource source = MediaSource.OwnerSupplied, string alt = "A bayou", bool decorative = false) =>
        new() { Source = source, Alt = alt, IsDecorative = decorative, FileName = "abc", Width = 800, Height = 600 };

    [Fact]
    public void The_catalog_is_fixed_in_the_specs_order_and_knows_only_those_slugs()
    {
        Assert.Equal(["houma", "bayou-cane", "thibodaux", "west-end"], CommunityCatalog.Slugs);
        Assert.Equal(["houma", "thibodaux"], CommunityCatalog.HomeFeatured);
        Assert.True(CommunityCatalog.IsKnown("houma"));
        Assert.False(CommunityCatalog.IsKnown("nowhere"));
        Assert.Equal("community-bayou-cane", CommunityCatalog.PageKey("bayou-cane"));
    }

    [Fact]
    public void A_community_is_public_only_when_published_with_a_name_and_a_headline()
    {
        Assert.True(new Community("houma", "Houma", "Life in Houma", null, null, Page()).IsPublic);
        Assert.False(new Community("houma", "Houma", "Life in Houma", null, null, Page(published: false)).IsPublic);
        Assert.False(new Community("houma", "", "Life in Houma", null, null, Page()).IsPublic);
        Assert.False(new Community("houma", "Houma", null, null, null, Page()).IsPublic);
    }

    [Fact]
    public void A_photograph_without_a_source_or_a_description_is_never_used()
    {
        Assert.False(Community.PlacePhotoOk(null));
        Assert.False(Community.PlacePhotoOk(Photo(MediaSource.Unknown)));
        Assert.False(Community.PlacePhotoOk(Photo(alt: " ")));
        Assert.True(Community.PlacePhotoOk(Photo(alt: "", decorative: true)));
        var card = Photo(alt: "Card");
        var hero = Photo(alt: "Hero");
        var c = new Community("houma", "Houma", "x", null, null, Page(hero: hero, card: card));
        Assert.Same(card, c.CardPhoto);
        Assert.Same(hero, c.HeroPhoto);
        Assert.Same(hero, new Community("houma", "Houma", "x", null, null, Page(hero: hero)).CardPhoto);
        Assert.Null(new Community("houma", "Houma", "x", null, null, Page(hero: Photo(MediaSource.Unknown))).CardPhoto);
    }

    [Theory]
    [InlineData("This is a safe neighborhood.", "safe neighborhood")]
    [InlineData("Great Schools nearby", "great schools")]
    [InlineData("A FAMILY-FRIENDLY place", "family-friendly")]
    [InlineData("The house won’t flood", "won't flood")]
    public void Banned_phrases_are_found_whatever_their_case(string text, string phrase) => Assert.Contains(phrase, CopyRules.Find(text));

    [Theory]
    [InlineData("")]
    [InlineData("Explore the parish seat of Terrebonne Parish, its downtown, waterways and residential areas.")]
    [InlineData("Conditions vary by address; check flood maps.")]
    public void Ordinary_text_has_no_banned_phrase(string text) => Assert.DoesNotContain("safe neighborhood", CopyRules.Find(text));

    [Fact]
    public void No_seeded_community_text_contains_a_banned_phrase()
    {
        foreach (var (key, text) in Seeder.LoadContent().Blocks.Where(b => b.Key.StartsWith("community") || b.Key.StartsWith("home.6")))
            Assert.True(CopyRules.Find(text).Count == 0, $"{key}: {string.Join(", ", CopyRules.Find(text))}");
    }
}

public class CommunitySeedingTests : IDisposable
{
    private readonly TestDatabase database = new();
    public void Dispose() => database.Dispose();

    [Fact]
    public async Task A_fresh_database_has_the_four_pages_with_the_specs_flags_and_every_block()
    {
        await using var db = database.Open();
        await Seeder.SeedAsync(db, "");
        var pages = await db.SitePages.AsNoTracking().Where(p => p.Key.StartsWith("community-")).OrderBy(p => p.Id).ToListAsync();
        Assert.Equal(["community-houma", "community-bayou-cane", "community-thibodaux", "community-west-end"], pages.Select(p => p.Key));
        Assert.Equal([true, true, true, false], pages.Select(p => p.Published));
        Assert.Equal("Houma Real Estate & Community Guide | Beautiful Day Realty", pages[0].Title);
        Assert.Equal("Explore the West End area with practical homebuying and relocation guidance from Beautiful Day Realty.", pages[3].MetaDescription);
        var blocks = await db.ContentBlocks.AsNoTracking().ToDictionaryAsync(b => b.Key, b => b.Text);
        foreach (var key in new[]
        {
            "communities.1.headline", "communities.1.body", "communities.2.headline", "communities.3.headline", "communities.3.body",
            "community.2.headline", "community.2.body", "community.3.headline", "community.3.body",
            "community-houma.name", "community-houma.1.headline", "community-houma.1.body",
            "community-bayou-cane.name", "community-thibodaux.1.body", "community-west-end.1.body",
            "home.6.link", "home.6.region.title", "home.6.region.link",
        }) Assert.True(blocks.ContainsKey(key) && blocks[key].Length > 0, key);
        Assert.Equal("Life in Houma", blocks["community-houma.1.headline"]);
        Assert.False(blocks.ContainsKey("community-houma.2.body"));
    }

    [Fact]
    public async Task Reseeding_changes_nothing_keeps_an_edited_block_and_keeps_an_unpublished_page_unpublished()
    {
        await using (var db = database.Open())
        {
            await Seeder.SeedAsync(db, "");
            (await db.ContentBlocks.SingleAsync(b => b.Key == "community-houma.1.headline")).Text = "Our own words";
            (await db.SitePages.SingleAsync(p => p.Key == "community-thibodaux")).Published = false;
            await db.SaveChangesAsync();
        }
        await using var again = database.Open();
        var before = await again.ContentBlocks.CountAsync();
        await Seeder.SeedAsync(again, "");
        Assert.Equal(before, await again.ContentBlocks.CountAsync());
        Assert.Equal("Our own words", (await again.ContentBlocks.AsNoTracking().SingleAsync(b => b.Key == "community-houma.1.headline")).Text);
        Assert.False((await again.SitePages.AsNoTracking().SingleAsync(p => p.Key == "community-thibodaux")).Published);
        Assert.True((await again.SitePages.AsNoTracking().SingleAsync(p => p.Key == "community-houma")).Published);
    }
}

public class CommunityComponentTests
{
    private static async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        await using var sp = new ServiceCollection().AddLogging().AddClassicTheme().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(sp, sp.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters))).ToHtmlString());
    }

    [Fact]
    public async Task TextTile_is_a_list_item_with_a_heading_one_link_and_no_image()
    {
        var html = await RenderAsync<TextTile>(new() { ["Title"] = "Houma", ["Text"] = "About Houma.", ["LinkLabel"] = "Explore Houma", ["Href"] = "/communities/houma" });
        Assert.Contains("<li class=\"tile tile--text\">", html);
        Assert.Contains("<h3>Houma</h3>", html);
        Assert.Single(Regex.Matches(html, "<a "));
        Assert.Contains("href=\"/communities/houma\"", html);
        Assert.DoesNotContain("<img", html);
    }

    private static Community Make(Media? card)
    {
        var page = new SitePage { Key = "community-houma", Published = true, CardMedia = card };
        return new Community("houma", "Houma", "Life in Houma", "About Houma.", null, page);
    }

    [Fact]
    public async Task CommunityTile_is_a_text_tile_in_text_mode_and_an_image_tile_in_photo_mode()
    {
        var photo = new Media { Source = MediaSource.OwnerSupplied, Alt = "A bayou scene", FileName = "abc", Width = 800, Height = 600 };
        var text = await RenderAsync<CommunityTile>(new() { ["Community"] = Make(photo), ["Photos"] = false });
        Assert.Contains("tile--text", text);
        Assert.DoesNotContain("<img", text);
        var picture = await RenderAsync<CommunityTile>(new() { ["Community"] = Make(photo), ["Photos"] = true });
        Assert.DoesNotContain("tile--text", picture);
        Assert.Contains("alt=\"A bayou scene\"", picture);
        Assert.Contains("Explore Houma", picture);
        var noPhoto = await RenderAsync<CommunityTile>(new() { ["Community"] = Make(null), ["Photos"] = true });
        Assert.Contains("tile--text", noPhoto);
        Assert.DoesNotContain("<img", noPhoto);
    }
}

/// <summary>Public pages for the communities, with the published flags and photographs changed per test.</summary>
public class CommunityPublicTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private static readonly string[] Slugs = ["houma", "bayou-cane", "thibodaux", "west-end"];

    private async Task StartAsync()
    {
        foreach (var slug in Slugs)
        {
            await factory.UpdatePageAsync("community-" + slug, p => { p.Published = slug != "west-end"; p.HeroMediaId = null; p.CardMediaId = null; });
        }
        await factory.UpdatePageAsync("communities", p => { p.Published = true; p.HeroMediaId = null; p.CardMediaId = null; });
    }

    private async Task<int> PhotoAsync(MediaSource source = MediaSource.OwnerSupplied) => (await factory.AddPortraitAsync(source, "A bayou scene")).Id;

    private static string Norm(string s) => Regex.Replace(s, @"\s+", " ").Trim();

    [Fact]
    public async Task The_index_and_three_pages_are_200_west_end_and_unknown_are_404()
    {
        await StartAsync();
        var client = factory.CreateSiteClient();
        foreach (var path in new[] { "/communities", "/communities/houma", "/communities/bayou-cane", "/communities/thibodaux" })
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);
        foreach (var path in new[] { "/communities/west-end", "/communities/nowhere" })
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task West_End_appears_in_no_public_page_and_no_meta_description()
    {
        await StartAsync();
        foreach (var path in new[] { "/", "/communities", "/communities/houma", "/communities/bayou-cane", "/communities/thibodaux", "/relocate", "/contact", "/our-team" })
        {
            var html = await (await factory.CreateSiteClient().GetAsync(path)).Content.ReadAsStringAsync();
            Assert.DoesNotContain("West End", html);
        }
        var doc = await factory.GetDocAsync("/communities");
        Assert.Equal("Discover Houma, Bayou Cane and Thibodaux and nearby South Louisiana communities.", doc.QuerySelector("meta[name=description]")!.GetAttribute("content"));
    }

    [Fact]
    public async Task Header_footer_and_relocate_link_to_the_communities()
    {
        await StartAsync();
        var home = await factory.GetDocAsync("/");
        Assert.Contains(home.QuerySelectorAll("header a"), a => a.TextContent.Trim() == "Communities" && a.GetAttribute("href") == "/communities");
        Assert.Contains(home.QuerySelectorAll("footer a"), a => a.TextContent.Trim() == "Communities" && a.GetAttribute("href") == "/communities");
        var relocate = await factory.GetDocAsync("/relocate");
        Assert.Contains(relocate.QuerySelectorAll("main a"), a => a.TextContent.Trim().StartsWith("Explore Communities"));
    }

    [Fact]
    public async Task Text_mode_lists_three_text_tiles_with_no_image_and_each_page_is_a_text_intro()
    {
        await StartAsync();
        var doc = await factory.GetDocAsync("/communities");
        Assert.Single(doc.QuerySelectorAll("h1"));
        Assert.Equal("Find your place in South Louisiana.", Norm(doc.QuerySelector("h1")!.TextContent));
        Assert.Equal(3, doc.QuerySelectorAll("main ul.tile-grid li.tile--text").Length);
        Assert.Empty(doc.QuerySelectorAll("main ul.tile-grid img"));
        Assert.Equal(["Houma", "Bayou Cane", "Thibodaux"], doc.QuerySelectorAll("main ul.tile-grid h3").Select(h => h.TextContent.Trim()));
        Assert.NotNull(doc.QuerySelector("section.hero--text"));
        Assert.DoesNotContain(doc.QuerySelectorAll("img"), i => string.IsNullOrEmpty(i.GetAttribute("src")));
        Assert.Contains(doc.QuerySelectorAll("main a"), a => a.GetAttribute("href") == "/communities/houma" && a.TextContent.Contains("Explore Houma"));
        Assert.Contains(doc.QuerySelectorAll("main a.button"), a => a.GetAttribute("href") == "/contact");

        var page = await factory.GetDocAsync("/communities/houma");
        Assert.Single(page.QuerySelectorAll("h1"));
        Assert.Equal("Life in Houma", Norm(page.QuerySelector("h1")!.TextContent));
        Assert.NotNull(page.QuerySelector("section.hero--text"));
        Assert.Empty(page.QuerySelectorAll("main img"));
        Assert.Equal("What to consider before moving", page.QuerySelector("main h2")!.TextContent.Trim());
        Assert.Contains("Houma Real Estate & Community Guide", page.Title);
        Assert.Equal(["Communities", "Houma"], page.QuerySelectorAll("nav.breadcrumbs li").Skip(1).Select(l => l.TextContent.Trim()));
        Assert.DoesNotContain(page.QuerySelectorAll("main a"), a => a.GetAttribute("href") == "/search");
        Assert.DoesNotContain(page.QuerySelectorAll("main a"), a => a.GetAttribute("href") == "/guides"); // no guide is published yet
    }

    [Fact]
    public async Task Home_band_in_text_mode_is_an_ink_section_with_text_tiles_and_the_trailing_link()
    {
        await StartAsync();
        var home = await factory.GetDocAsync("/");
        var band = Assert.Single(home.QuerySelectorAll("section.surface-ink"));
        Assert.Equal(3, band.QuerySelectorAll("li.tile--text").Length);
        Assert.Empty(band.QuerySelectorAll("img"));
        Assert.Contains(band.QuerySelectorAll("a"), a => a.GetAttribute("href") == "/communities" && a.TextContent.Contains("Explore all communities"));
        Assert.Equal("Life along the bayou.", Norm(band.QuerySelector("h2")!.TextContent));
        Assert.Empty(home.QuerySelectorAll("[style]"));
        Assert.DoesNotContain(home.QuerySelectorAll("img"), i => string.IsNullOrEmpty(i.GetAttribute("src")));
    }

    [Fact]
    public async Task Section_order_on_home_ends_with_communities_before_the_closing_band()
    {
        await StartAsync();
        await factory.MakeAgentPublicAsync("karly-rodrigue");
        await factory.MakeAgentPublicAsync("angela-fanguy");
        var home = await factory.GetDocAsync("/");
        var sections = home.QuerySelectorAll("main > section").ToList();
        var ink = sections.FindIndex(s => s.ClassList.Contains("surface-ink"));
        var closing = sections.FindIndex(s => s.ClassList.Contains("closing-band"));
        var agents = sections.FindIndex(s => s.QuerySelectorAll("li.tile").Any(t => t.QuerySelector(".tile__role") is not null));
        Assert.True(agents >= 0 && agents < ink && ink < closing, $"agents {agents}, communities {ink}, closing {closing}");
        Assert.Equal(sections.Count - 1, closing);
        await factory.ResetAgentsAsync();
    }

    [Fact]
    public async Task Unpublishing_all_three_removes_the_pages_the_header_item_the_footer_link_and_the_home_band()
    {
        await StartAsync();
        foreach (var slug in new[] { "houma", "bayou-cane", "thibodaux" }) await factory.UpdatePageAsync("community-" + slug, p => p.Published = false);
        var client = factory.CreateSiteClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/communities")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/communities/houma")).StatusCode);
        var home = await factory.GetDocAsync("/");
        Assert.DoesNotContain(home.QuerySelectorAll("header a"), a => a.TextContent.Trim() == "Explore");
        Assert.DoesNotContain(home.QuerySelectorAll("footer a"), a => a.TextContent.Trim() == "Communities");
        Assert.Empty(home.QuerySelectorAll("section.surface-ink"));
        foreach (var href in home.QuerySelectorAll("a[href]").Select(a => a.GetAttribute("href")!).Where(h => h.StartsWith('/') && !h.StartsWith("//")).Distinct())
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(href)).StatusCode);
        var relocate = await factory.GetDocAsync("/relocate");
        Assert.DoesNotContain(relocate.QuerySelectorAll("main a"), a => a.TextContent.Contains("Explore Communities"));
    }

    [Fact]
    public async Task Publishing_west_end_makes_it_public_and_adds_it_to_the_lists_and_the_description()
    {
        await StartAsync();
        await factory.UpdatePageAsync("community-west-end", p => p.Published = true);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateSiteClient().GetAsync("/communities/west-end")).StatusCode);
        var doc = await factory.GetDocAsync("/communities");
        Assert.Equal(4, doc.QuerySelectorAll("main ul.tile-grid li.tile--text").Length);
        Assert.Contains("West End", doc.QuerySelector("meta[name=description]")!.GetAttribute("content"));
        await factory.UpdatePageAsync("community-west-end", p => p.Published = false);
    }

    [Fact]
    public async Task A_published_community_without_a_heading_is_not_public()
    {
        await StartAsync();
        await factory.UpdateBlockAsync("community-bayou-cane.1.headline", "");
        try
        {
            Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/communities/bayou-cane")).StatusCode);
            Assert.Equal(2, (await factory.GetDocAsync("/communities")).QuerySelectorAll("li.tile--text").Length);
        }
        finally { await factory.UpdateBlockAsync("community-bayou-cane.1.headline", "Life in Bayou Cane"); }
    }

    [Fact]
    public async Task Photo_mode_uses_a_photographic_hero_image_tiles_and_the_home_region_tile()
    {
        await StartAsync();
        var hero = await PhotoAsync();
        await factory.UpdatePageAsync("community-houma", p => p.HeroMediaId = hero);
        var page = await factory.GetDocAsync("/communities/houma");
        Assert.NotNull(page.QuerySelector("section.hero--photo.hero--page"));

        foreach (var slug in new[] { "houma", "bayou-cane", "thibodaux" })
        {
            var id = await PhotoAsync();
            await factory.UpdatePageAsync("community-" + slug, p => p.CardMediaId = id);
        }
        var index = await factory.GetDocAsync("/communities");
        Assert.Equal(3, index.QuerySelectorAll("main ul.tile-grid li.tile img.tile__media").Length);
        Assert.Empty(index.QuerySelectorAll("li.tile--text"));

        // No region photograph yet: the home band stays text.
        var textHome = await factory.GetDocAsync("/");
        Assert.Equal(3, textHome.QuerySelectorAll("section.surface-ink li.tile--text").Length);

        var region = await PhotoAsync();
        await factory.UpdatePageAsync("communities", p => p.CardMediaId = region);
        var home = await factory.GetDocAsync("/");
        var band = Assert.Single(home.QuerySelectorAll("section.surface-ink"));
        Assert.Equal(["Houma", "Thibodaux", "Bayou living"], band.QuerySelectorAll("li.tile h3").Select(h => h.TextContent.Trim()));
        Assert.Equal(3, band.QuerySelectorAll("img").Length);
        Assert.Contains(band.QuerySelectorAll("a").Select(a => a.GetAttribute("href")), h => h == "/communities");
        Assert.DoesNotContain(band.QuerySelectorAll("a"), a => a.TextContent.Contains("Explore all communities"));

        // One photograph with no recorded source: the band falls back to text; the list shows no image for it.
        await using (var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync())
        {
            var thibodaux = await db.SitePages.Include(p => p.CardMedia).SingleAsync(p => p.Key == "community-thibodaux");
            thibodaux.CardMedia!.Source = MediaSource.Unknown;
            await db.SaveChangesAsync();
        }
        factory.Services.GetRequiredService<SiteContent>().Invalidate();
        var fallback = await factory.GetDocAsync("/");
        Assert.Equal(3, fallback.QuerySelectorAll("section.surface-ink li.tile--text").Length);
        Assert.Empty(fallback.QuerySelectorAll("section.surface-ink img"));
        Assert.Empty((await factory.GetDocAsync("/communities")).QuerySelectorAll("main ul.tile-grid img"));
        await StartAsync();
    }
}
