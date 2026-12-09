using System.Text.RegularExpressions;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

/// <summary>Slice V1 (visual fidelity): the home page, the shared shell, the seed sets and the font files.</summary>
public class V1HomeTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private static string Norm(string s) => Regex.Replace(s, @"\s+", " ").Trim();

    [Fact]
    public async Task Home_hero_has_the_eyebrow_two_line_headline_full_bleed_photograph_and_two_buttons()
    {
        var doc = await factory.GetDocAsync("/");
        var h1 = Assert.Single(doc.QuerySelectorAll("h1"));
        Assert.Equal("Every beautiful day begins with home.", Norm(h1.TextContent));
        var lines = h1.QuerySelectorAll("span");
        Assert.Equal(2, lines.Length);
        Assert.Equal("em", lines[^1].ParentElement!.LocalName);
        Assert.Equal("begins with home.", lines[^1].TextContent.Trim());
        Assert.Equal("Rooted in South Louisiana", doc.QuerySelector(".hero .eyebrow")!.TextContent.Trim());
        Assert.Equal("Local expertise. Genuine connections. A place to call your own.", doc.QuerySelector(".hero__lede")!.TextContent.Trim());

        var hero = Assert.Single(doc.QuerySelectorAll("section.hero--photo.hero--home"));
        var img = Assert.Single(hero.QuerySelectorAll("img"));
        Assert.False(string.IsNullOrWhiteSpace(img.GetAttribute("alt")));
        Assert.False(string.IsNullOrWhiteSpace(img.GetAttribute("width")));
        Assert.False(string.IsNullOrWhiteSpace(img.GetAttribute("height")));
        Assert.Contains("w", img.GetAttribute("srcset"));
        Assert.Equal("eager", img.GetAttribute("loading"));
        Assert.Equal("high", img.GetAttribute("fetchpriority"));
        Assert.StartsWith("(max-width: 40rem) 480px, max(100vw,", img.GetAttribute("sizes"));

        var buttons = hero.QuerySelectorAll(".actions a").Select(a => $"{a.TextContent.Trim()}>{a.GetAttribute("href")}").ToArray();
        Assert.Equal(new[] { "Explore properties>/buy" }, buttons); // no search address configured; no agent public yet, so no team link
        Assert.DoesNotContain("button--secondary", hero.QuerySelectorAll(".actions a")[0].ClassName);
    }

    [Fact]
    public async Task Home_has_the_trust_line_and_exactly_four_image_tiles()
    {
        var doc = await factory.GetDocAsync("/");
        var strip = doc.QuerySelector(".trust-strip")!;
        Assert.Equal("Locally Owned · Personal Service · South Louisiana Expertise", strip.TextContent.Trim());
        Assert.Equal("p", strip.FirstElementChild!.LocalName);
        var beforeStrip = strip.PreviousElementSibling!;
        if (beforeStrip.ClassList.Contains("quick-links")) beforeStrip = beforeStrip.PreviousElementSibling!; // S12b: the quick links sit between the hero and the strip
        Assert.True(beforeStrip.ClassList.Contains("hero--photo"));

        var tiles = doc.QuerySelectorAll("main .tile:not(.tile--text)");
        Assert.Equal(4, tiles.Length);
        var expected = new[]
        {
            ("Buying a home", "Explore buying →", "/buy"),
            ("Selling your home", "Explore selling →", "/sell"),
            ("Relocating here", "Explore relocation →", "/relocate"),
            ("Rentals", "Explore rentals →", "/rentals"),
        };
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].Item1, tiles[i].QuerySelector("h3")!.TextContent.Trim());
            var link = Assert.Single(tiles[i].QuerySelectorAll("a"));
            Assert.Equal(expected[i].Item2, Norm(link.TextContent));
            Assert.Equal("tile__link", link.ClassName);
            Assert.Equal(expected[i].Item3, link.GetAttribute("href"));
            var img = Assert.Single(tiles[i].QuerySelectorAll("img"));
            Assert.False(string.IsNullOrWhiteSpace(img.GetAttribute("alt")));
            Assert.Equal("lazy", img.GetAttribute("loading"));
        }
        Assert.Equal("A place to call your own.", Norm(doc.QuerySelector("main .section-intro h2")!.TextContent));
        Assert.Equal("Your next chapter", doc.QuerySelector("main .section-intro .eyebrow")!.TextContent.Trim());
        Assert.Null(doc.QuerySelector("main .rental-line"));
    }

    [Fact]
    public async Task No_image_box_is_ever_empty_and_no_placeholder_wording_exists()
    {
        foreach (var route in Spec.Routes)
        {
            var doc = await factory.GetDocAsync(route);
            Assert.All(doc.QuerySelectorAll(".tile:not(.tile--text), .hero--photo"), e => Assert.NotEmpty(e.QuerySelectorAll("img")));
            var html = doc.DocumentElement.OuterHtml;
            Assert.DoesNotContain("Approved photography required", html);
            Assert.DoesNotContain("Visual reference only", html);
        }
        foreach (var file in Directory.EnumerateFiles(RepoRoot.Combine("src"), "*.*", SearchOption.AllDirectories)
                     .Where(f => (f.EndsWith(".razor") || f.EndsWith(".cs") || f.EndsWith(".css") || f.EndsWith(".json")) && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("Approved photography required", text);
            Assert.DoesNotContain("Visual reference only", text);
        }
    }

    [Fact]
    public async Task Home_footer_has_services_and_company_navs_and_legal_links_only_in_the_legal_nav()
    {
        var doc = await factory.GetDocAsync("/");
        string[] Links(string label) => doc.QuerySelectorAll($"footer nav[aria-label={label}] a").Select(a => a.TextContent.Trim()).ToArray();
        Assert.Equal(new[] { "Buy", "Sell", "Relocate", "Rentals" }, Links("Services")); // the footer keeps Relocate and Rentals
        Assert.Equal(new[] { "Communities", "Contact" }, Links("Company")); // Our Team and Guides are not live yet
        Assert.Equal(new[] { "Privacy Policy", "Accessibility" }, Links("Legal"));
        var outside = doc.QuerySelectorAll("footer a").Where(a => a.GetAttribute("href") is "/privacy" or "/accessibility" && a.Closest("nav[aria-label=Legal]") is null);
        Assert.Empty(outside);
    }

    [Fact]
    public async Task Header_has_no_guides_relocate_or_rentals_and_lets_talk_ends_each_list()
    {
        var doc = await factory.GetDocAsync("/");
        var header = doc.QuerySelector("header")!.TextContent;
        Assert.DoesNotContain("Guides", header);
        Assert.DoesNotContain("Relocate", header);
        Assert.DoesNotContain("Rentals", header);
        Assert.Equal(new[] { "Buy", "Sell", "Explore", "Buy", "Sell", "Explore" }, doc.QuerySelectorAll("header .site-nav__link").Select(a => a.TextContent.Trim()).ToArray()); // desktop list, then the menu panel
        Assert.Equal(2, doc.QuerySelectorAll("header a.button[href='/contact']").Length);
        Assert.All(doc.QuerySelectorAll("header ul"), ul => Assert.Equal("Let’s talk", ul.QuerySelector("li:last-child a")!.TextContent.Trim()));
    }

    [Fact]
    public async Task Closing_band_is_linen_with_the_centred_wrapper_and_lets_talk_goes_to_contact_without_a_verified_phone()
    {
        var doc = await factory.GetDocAsync("/");
        var band = doc.QuerySelector("section.closing-band.surface-linen")!;
        Assert.NotNull(band.QuerySelector(".closing-band__inner h2 em"));
        Assert.Equal("Your next chapter starts here.", Norm(band.QuerySelector("h2")!.TextContent));
        var link = band.QuerySelector(".actions a")!;
        Assert.Equal("Let’s talk →", Norm(link.TextContent));
        Assert.Equal("/contact", link.GetAttribute("href"));
    }

    [Fact]
    public async Task Home_section_order_is_hero_quick_trust_services_and_closing_when_no_agent_is_public()
    {
        var doc = await factory.GetDocAsync("/");
        var order = doc.QuerySelectorAll("main > *").Where(e => e.LocalName != "script").Select(e => e.ClassList.Contains("hero") ? "hero" : e.ClassList.Contains("quick-links") ? "quick" : e.ClassList.Contains("trust-strip") ? "trust" : e.ClassList.Contains("closing-band") ? "closing" : "section").ToArray();
        Assert.Equal(new[] { "hero", "quick", "trust", "section", "section", "closing" }, order); // services, then the communities band (S5)
    }
}

public class V1MissingPhotoTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private async Task<(int? Hero, int? Card)> SetAsync(string key, Func<SitePage, (int? Hero, int? Card)> change)
    {
        (int? Hero, int? Card) before = default;
        await factory.UpdatePageAsync(key, p => { before = (p.HeroMediaId, p.CardMediaId); (p.HeroMediaId, p.CardMediaId) = change(p); });
        return before;
    }

    [Fact]
    public async Task With_the_home_hero_cleared_home_is_text_only_and_gate_G9_is_open()
    {
        var before = await SetAsync("home", _ => (null, null));
        try
        {
            var doc = await factory.GetDocAsync("/");
            Assert.NotNull(doc.QuerySelector("section.hero--text"));
            Assert.Empty(doc.QuerySelectorAll("section.hero--photo"));
            Assert.False(await PhotographyReadyAsync());
        }
        finally
        {
            await SetAsync("home", _ => before);
        }
        Assert.True(await PhotographyReadyAsync());
    }

    [Fact]
    public async Task With_a_card_image_and_hero_image_cleared_on_sell_three_tiles_render()
    {
        var before = await SetAsync("sell", _ => (null, null));
        try
        {
            var doc = await factory.GetDocAsync("/");
            Assert.Equal(new[] { "Buying a home", "Relocating here", "Rentals" }, doc.QuerySelectorAll("main .tile:not(.tile--text) h3").Select(h => h.TextContent.Trim()).ToArray());
            Assert.False(await PhotographyReadyAsync());
        }
        finally
        {
            await SetAsync("sell", _ => before);
        }
    }

    [Fact]
    public async Task A_card_without_a_card_image_falls_back_to_the_hero_image()
    {
        var media = await ReadAsync(db => db.SitePages.Where(p => p.Key == "buy").Select(p => p.CardMediaId).SingleAsync());
        var before = await SetAsync("buy", p => (media, null));
        try
        {
            Assert.Equal(4, (await factory.GetDocAsync("/")).QuerySelectorAll("main .tile:not(.tile--text)").Length);
        }
        finally
        {
            await SetAsync("buy", _ => before);
        }
    }

    [Fact]
    public async Task A_stock_photograph_with_an_unknown_source_keeps_G9_open()
    {
        var id = await ReadAsync(db => db.SitePages.Where(p => p.Key == "home").Select(p => p.HeroMediaId!.Value).SingleAsync());
        await Mutate(id, MediaSource.Unknown);
        try { Assert.False(await PhotographyReadyAsync()); }
        finally { await Mutate(id, MediaSource.Stock); }
        Assert.True(await PhotographyReadyAsync());
    }

    private async Task Mutate(int mediaId, MediaSource source)
    {
        await using var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        (await db.Media.SingleAsync(m => m.Id == mediaId)).Source = source;
        await db.SaveChangesAsync();
        factory.Services.GetRequiredService<SiteContent>().Invalidate();
    }

    private async Task<T> ReadAsync<T>(Func<SiteDbContext, Task<T>> read)
    {
        await using var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        return await read(db);
    }

    private Task<bool> PhotographyReadyAsync() => ReadAsync(async db =>
        LaunchChecklist.PhotographyReady(await db.SitePages.AsNoTracking().Include(p => p.HeroMedia).Include(p => p.CardMedia).ToDictionaryAsync(p => p.Key)));
}

public class V1HeaderRuleTests
{
    private sealed class Live(params string[] keys) : ILiveRoutes
    {
        public Task<bool> IsLiveAsync(string pageKey) => Task.FromResult(keys.Contains(pageKey));
    }

    private static async Task<string[]> Header(params string[] live) =>
        (await SiteNavItems.HeaderAsync(new Live(live))).Select(i => $"{i.Label}>{i.Href}").ToArray();

    [Fact]
    public async Task Explore_points_at_communities_when_live()
    {
        Assert.Equal(new[] { "Buy>/buy", "Explore>/communities", "Our Team>/our-team" }, await Header("buy", "communities", "guides", "our-team"));
    }

    [Fact]
    public async Task Explore_points_at_guides_when_only_guides_is_live()
    {
        Assert.Equal(new[] { "Buy>/buy", "Explore>/guides" }, await Header("buy", "guides"));
    }

    [Fact]
    public async Task Explore_is_left_out_when_neither_is_live_and_items_keep_their_order()
    {
        Assert.Equal(new[] { "Buy>/buy", "Sell>/sell" }, await Header("rentals", "relocate", "sell", "buy"));
    }
}

public sealed class V1SeedTests : IDisposable
{
    private readonly TestDatabase database = new();
    public void Dispose() => database.Dispose();

    private static Seeder.ContentUpdates Updates() => Seeder.LoadUpdates();

    [Fact]
    public async Task Content_update_set_applies_once_changes_old_text_and_deletes_old_blocks()
    {
        await using var db = database.Open();
        var old = new Seeder.SeedContent(new()
        {
            ["home.1.headline"] = "Every beautiful day begins with home.",
            ["home.1.body"] = "Buying, selling or starting a new chapter in South Louisiana? Beautiful Day Realty brings local knowledge and personal guidance to every step of your move.",
            ["home.2.headline"] = "Locally owned. Personally invested.",
            ["home.2.body"] = "Serving Houma and communities across Terrebonne and Lafourche parishes.",
            ["home.3.body"] = "Find a home that feels right, prepare to sell, explore a new community or plan a short-term stay.",
        }, []);
        await Seeder.SeedAsync(db, "", old, updates: new Seeder.ContentUpdates([]));
        Assert.DoesNotContain(db.SeedSets, s => s.Name == "content-2");

        await using var again = database.Open();
        await Seeder.SeedAsync(again, "", old, updates: Updates());
        var blocks = await again.ContentBlocks.AsNoTracking().ToDictionaryAsync(b => b.Key, b => b.Text);
        Assert.Equal("Every beautiful day\nbegins with home.", blocks["home.1.headline"]); // content-2, then content-4
        Assert.Equal("Local expertise. Genuine connections. A place to call your own.", blocks["home.1.body"]);
        Assert.DoesNotContain("home.2.headline", blocks.Keys);
        Assert.DoesNotContain("home.2.body", blocks.Keys);
        Assert.DoesNotContain("home.3.body", blocks.Keys);
        Assert.Contains(await again.SeedSets.AsNoTracking().ToListAsync(), s => s.Name == "content-2");
        Assert.Contains(await again.SeedSets.AsNoTracking().ToListAsync(), s => s.Name == "content-4");
    }

    [Fact]
    public async Task Content_update_set_leaves_an_edited_block_alone_and_a_second_start_changes_nothing()
    {
        await using var db = database.Open();
        var seed = Seeder.LoadContent();
        await Seeder.SeedAsync(db, "", seed, updates: new Seeder.ContentUpdates([]));
        (await db.ContentBlocks.SingleAsync(b => b.Key == "home.1.body")).Text = "An editor's own wording.";
        await db.SaveChangesAsync();
        db.ContentBlocks.Add(new ContentBlock { Key = "home.2.headline", Text = "Edited by the editor" });
        await db.SaveChangesAsync();

        await using var again = database.Open();
        await Seeder.SeedAsync(again, "", seed, updates: Updates());
        var blocks = await again.ContentBlocks.AsNoTracking().ToDictionaryAsync(b => b.Key, b => b.Text);
        Assert.Equal("An editor's own wording.", blocks["home.1.body"]);
        Assert.Equal("Edited by the editor", blocks["home.2.headline"]); // text differs from `from`, so it is not deleted

        await using var third = database.Open();
        var before = string.Join("|", (await third.ContentBlocks.AsNoTracking().OrderBy(b => b.Key).ToListAsync()).Select(b => b.Key + "=" + b.Text));
        await Seeder.SeedAsync(third, "", seed, updates: Updates());
        await using var fourth = database.Open();
        var after = string.Join("|", (await fourth.ContentBlocks.AsNoTracking().OrderBy(b => b.Key).ToListAsync()).Select(b => b.Key + "=" + b.Text));
        Assert.Equal(before, after);
        Assert.Single(await fourth.SeedSets.Where(s => s.Name == "content-2").ToListAsync());
    }
}

public class V1PhotoTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private static string PhotoDir => RepoRoot.Combine("src", "BeautifulDay.Web", "Data", "Seed", "photos");

    [Fact]
    public void Every_seed_photo_has_a_complete_entry_and_a_ledger_row()
    {
        var entries = PhotoSeeder.Load().Photos;
        var ledger = File.ReadAllText(RepoRoot.Combine("docs", "PHOTO_CREDITS.md"));
        var files = Directory.GetFiles(PhotoDir, "*.jpg").Select(Path.GetFileName).ToList();
        Assert.Equal(entries.Count, files.Count);
        foreach (var file in files)
        {
            var entry = Assert.Single(entries, e => e.File == file);
            foreach (var value in new[] { entry.Slot, entry.Alt, entry.Credit, entry.SourceUrl, entry.License, entry.AcquiredOn, entry.RightsNote })
            {
                Assert.False(string.IsNullOrWhiteSpace(value), $"{file} has a blank provenance field");
            }
            Assert.True(entry.SourceUrl.StartsWith("https://unsplash.com/photos/") || entry.SourceUrl.StartsWith("https://www.pexels.com/photo/"), $"{file} source URL is not a photograph page on Unsplash or Pexels");
            Assert.Contains(file!, ledger);
            Assert.Contains(entry.SourceUrl, ledger);
        }
        Assert.Equal(new[] { "H1", "H1", "S1", "S2", "S3", "S4" }, entries.Select(e => e.Slot).Order().ToArray()); // two H1 files: the retired porch photograph and its V3 replacement (photos-2)
    }

    [Fact]
    public void Seed_photos_are_large_enough_clean_jpegs()
    {
        foreach (var file in Directory.GetFiles(PhotoDir, "*.jpg"))
        {
            var bytes = File.ReadAllBytes(file);
            Assert.Equal(new byte[] { 0xFF, 0xD8, 0xFF }, bytes[..3]);
            Assert.DoesNotContain("Exif\0\0", System.Text.Encoding.Latin1.GetString(bytes, 0, Math.Min(bytes.Length, 4096)));
            using var codec = SkiaSharp.SKCodec.Create(file);
            Assert.True(Math.Max(codec!.Info.Width, codec.Info.Height) <= 2700);
            Assert.True(Math.Max(codec.Info.Width, codec.Info.Height) >= 1500);
        }
    }

    [Fact]
    public async Task Photo_seeding_twice_creates_no_second_media_row_and_does_not_overwrite_an_admin_choice()
    {
        var factoryDb = factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>();
        int count, heroId;
        await using (var db = await factoryDb.CreateDbContextAsync())
        {
            count = await db.Media.CountAsync();
            Assert.Equal(PhotoSeeder.Load().Photos.Count, count);
            Assert.All(await db.Media.ToListAsync(), m =>
            {
                Assert.Equal(MediaSource.Stock, m.Source);
                Assert.False(string.IsNullOrWhiteSpace(m.Credit));
                Assert.StartsWith("https://", m.SourceUrl);
                Assert.NotNull(m.AcquiredOn);
            });
            heroId = (await db.SitePages.SingleAsync(p => p.Key == "home")).HeroMediaId!.Value;
        }

        // An admin replaces the home hero with another photograph; a later start must not bring the seeded one back.
        await factory.UpdatePageAsync("home", p => p.HeroMediaId = null);
        await Seeder.SeedAsync(factory.Services, factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>());
        await using (var db = await factoryDb.CreateDbContextAsync())
        {
            Assert.Equal(count, await db.Media.CountAsync());
            Assert.Null((await db.SitePages.SingleAsync(p => p.Key == "home")).HeroMediaId);
            Assert.Single(await db.SeedSets.Where(s => s.Name == PhotoSeeder.SetName).ToListAsync());
        }
        await factory.UpdatePageAsync("home", p => p.HeroMediaId = heroId);
    }

    [Fact]
    public async Task Seeded_photographs_are_served_from_the_media_folder_with_dimensions()
    {
        var doc = await factory.GetDocAsync("/");
        foreach (var img in doc.QuerySelectorAll("main img").OfType<IHtmlImageElement>())
        {
            Assert.StartsWith("/media/", img.GetAttribute("src"));
            Assert.Equal(System.Net.HttpStatusCode.OK, (await factory.CreateSiteClient().GetAsync(img.GetAttribute("src")!)).StatusCode);
        }
    }
}

public class V1FontTests
{
    [Fact]
    public void Three_woff2_files_within_budget_and_the_css_declares_the_italic_face_and_no_synthesis()
    {
        var dir = RepoRoot.Combine("src", "BeautifulDay.Web", "wwwroot", "fonts");
        var files = Directory.GetFiles(dir, "*.woff2");
        Assert.Equal(4, files.Length); // Classic's three, plus Playfair Display for the Signature theme (S12)
        Assert.Contains(files, f => f.EndsWith("cormorant-garamond-italic.woff2"));
        Assert.Contains(files, f => f.EndsWith("playfair-display.woff2"));
        Assert.True(files.Where(f => !f.EndsWith("playfair-display.woff2")).Sum(f => new FileInfo(f).Length) <= 160 * 1024); // Classic's budget
        var css = File.ReadAllText(RepoRoot.Combine("src", "BeautifulDay.Web", "wwwroot", "css", "site.css"));
        Assert.Matches(@"@font-face \{ font-family: 'Cormorant Garamond'; font-style: italic;[^}]*cormorant-garamond-italic\.woff2", css);
        Assert.Contains("font-synthesis: none;", css);
    }

    [Fact]
    public async Task Home_preloads_the_italic_font_and_other_pages_do_not()
    {
        await using var factory = new SiteFactory();
        var home = await factory.GetDocAsync("/");
        Assert.Contains(home.QuerySelectorAll("link[rel=preload][as=font]"), l => l.GetAttribute("href")!.Contains("cormorant-garamond-italic"));
        var sell = await factory.GetDocAsync("/sell");
        Assert.DoesNotContain(sell.QuerySelectorAll("link[rel=preload][as=font]"), l => l.GetAttribute("href")!.Contains("italic"));
    }
}
