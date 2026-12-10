using System.Net;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using BeautifulDay.Web.Seo;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

/// <summary>S13: editable web addresses, the grid layout and the aligned links.</summary>
public class CommunityGridUnitTests
{
    [Theory]
    [InlineData("Terrebonne Parish", "terrebonne-parish")]
    [InlineData("St. Mary Parish", "st-mary-parish")]
    [InlineData(" /communities/Houma/ ", "houma")]
    [InlineData("Côte Blanche", "cote-blanche")]
    [InlineData("Randy's  Bayou -- Place", "randys-bayou-place")]
    [InlineData("!!!", "")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Slugify_makes_a_url_segment(string? text, string expected) => Assert.Equal(expected, CommunityAddresses.Slugify(text));

    [Fact]
    public void Slugify_cuts_to_sixty_characters_without_a_trailing_hyphen()
    {
        var slug = CommunityAddresses.Slugify(string.Join(" ", Enumerable.Repeat("word", 20)));
        Assert.True(slug.Length <= 60);
        Assert.False(slug.EndsWith('-'));
        Assert.StartsWith("word-word", slug);
    }

    private static IReadOnlyDictionary<string, (string Address, IReadOnlyList<string> Old)> Resolve(Dictionary<string, string> blocks) =>
        CommunityAddresses.Resolve(CommunityCatalog.Slugs, k => blocks.GetValueOrDefault(k));

    private static Dictionary<string, string> Seeded() => new()
    {
        ["community-houma.name"] = "Houma", ["community-bayou-cane.name"] = "Bayou Cane", ["community-thibodaux.name"] = "Thibodaux", ["community-west-end.name"] = "West End",
    };

    [Fact]
    public void Seeded_names_resolve_to_the_ids_with_no_old_addresses()
    {
        var r = Resolve(Seeded());
        foreach (var id in CommunityCatalog.Slugs)
        {
            Assert.Equal(id, r[id].Address);
            Assert.Empty(r[id].Old);
        }
    }

    [Fact]
    public void A_renamed_community_with_no_stored_address_takes_the_name_and_keeps_its_id_as_old()
    {
        var blocks = Seeded();
        blocks["community-houma.name"] = "Terrebonne Parish";
        var r = Resolve(blocks);
        Assert.Equal("terrebonne-parish", r["houma"].Address);
        Assert.Equal(["houma"], r["houma"].Old);
    }

    [Fact]
    public void A_stored_address_wins_over_the_name()
    {
        var blocks = Seeded();
        blocks["community-houma.name"] = "Terrebonne Parish";
        blocks["community-houma.address"] = "the-parish";
        blocks["community-houma.old-addresses"] = "terrebonne-parish\nold-one";
        var r = Resolve(blocks);
        Assert.Equal("the-parish", r["houma"].Address);
        Assert.Equal(["terrebonne-parish", "old-one", "houma"], r["houma"].Old);
    }

    [Fact]
    public void Duplicate_names_make_the_second_fall_back_to_its_id()
    {
        var blocks = Seeded();
        blocks["community-houma.name"] = "Same";
        blocks["community-thibodaux.name"] = "Same";
        var r = Resolve(blocks);
        Assert.Equal("same", r["houma"].Address);
        Assert.Equal("thibodaux", r["thibodaux"].Address);
    }

    [Fact]
    public void A_stored_address_equal_to_another_communitys_id_is_ignored()
    {
        var blocks = Seeded();
        blocks["community-houma.address"] = "thibodaux";
        var r = Resolve(blocks);
        Assert.Equal("houma", r["houma"].Address);
        Assert.Equal("thibodaux", r["thibodaux"].Address);
        Assert.DoesNotContain("thibodaux", r["houma"].Old);
    }

    [Fact]
    public void Old_addresses_never_contain_any_current_address_and_an_old_address_claimed_twice_stays_with_the_earlier_community()
    {
        var blocks = Seeded();
        blocks["community-houma.address"] = "a";
        blocks["community-houma.old-addresses"] = "shared\nb";
        blocks["community-bayou-cane.address"] = "b";
        blocks["community-bayou-cane.old-addresses"] = "shared\na";
        var r = Resolve(blocks);
        Assert.Contains("shared", r["houma"].Old);
        Assert.DoesNotContain("shared", r["bayou-cane"].Old);
        var currents = r.Values.Select(v => v.Address).ToList();
        Assert.All(r.Values, v => Assert.Empty(v.Old.Intersect(currents)));
        Assert.DoesNotContain("b", r["houma"].Old);
    }

    private static SiteSnapshot Snap(params (string Key, string Text)[] blocks) =>
        new(new SiteSettings(), new Dictionary<string, SitePage>(), blocks.ToDictionary(b => b.Key, b => b.Text), [], []);

    [Theory]
    [InlineData(null, 3, null)]
    [InlineData("2", 2, "tile-grid--2")]
    [InlineData("3", 3, null)]
    [InlineData("4", 4, "tile-grid--4")]
    [InlineData("5", 3, null)]
    [InlineData("garbage", 3, null)]
    [InlineData("-2", 3, null)]
    public void Layout_columns_read_two_three_or_four_and_anything_else_is_three(string? stored, int columns, string? gridClass)
    {
        var layout = CommunityLayout.Read(stored is null ? Snap() : Snap((CommunityLayout.ColumnsKey, stored)));
        Assert.Equal(columns, layout.Columns);
        Assert.Equal(gridClass, layout.GridClass);
        Assert.Equal(CommunityLayout.Featured, layout.Cards);
    }

    [Theory]
    [InlineData(null, "featured")]
    [InlineData("text", "text")]
    [InlineData("photos", "photos")]
    [InlineData("featured", "featured")]
    [InlineData("grid", "featured")]
    public void Layout_cards_read_a_known_style_and_anything_else_is_featured(string? stored, string expected) =>
        Assert.Equal(expected, CommunityLayout.Read(stored is null ? Snap() : Snap((CommunityLayout.CardsKey, stored))).Cards);
}

public class CommunityGridTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private readonly Task<AdminSession> admin = AdminSession.SignedInAsync(factory);

    private static readonly string[] Slugs = ["houma", "bayou-cane", "thibodaux", "west-end"];
    private static readonly Dictionary<string, string> Names = new() { ["houma"] = "Houma", ["bayou-cane"] = "Bayou Cane", ["thibodaux"] = "Thibodaux", ["west-end"] = "West End" };

    private async Task<SiteDbContext> DbAsync() => await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();

    private HttpClient NoRedirect() => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });

    private async Task SetBlockAsync(string key, string? text)
    {
        await using var db = await DbAsync();
        var block = await db.ContentBlocks.SingleOrDefaultAsync(b => b.Key == key);
        if (text is null) { if (block is not null) db.ContentBlocks.Remove(block); }
        else if (block is null) db.ContentBlocks.Add(new ContentBlock { Key = key, Text = text });
        else block.Text = text;
        await db.SaveChangesAsync();
        factory.Services.GetRequiredService<SiteContent>().Invalidate();
    }

    private async Task ResetAsync()
    {
        await using (var db = await DbAsync())
        {
            db.ContentBlocks.RemoveRange(await db.ContentBlocks.Where(b => b.Key.StartsWith("community-") && (b.Key.EndsWith(".address") || b.Key.EndsWith(".old-addresses") || b.Key.StartsWith("community-home."))).ToListAsync());
            foreach (var slug in Slugs)
            {
                var page = await db.SitePages.SingleAsync(p => p.Key == "community-" + slug);
                page.Published = slug != "west-end"; page.HeroMediaId = null; page.CardMediaId = null;
                (await db.ContentBlocks.SingleAsync(b => b.Key == "community-" + slug + ".name")).Text = Names[slug];
            }
            (await db.SitePages.SingleAsync(p => p.Key == "communities")).CardMediaId = null;
            await db.SaveChangesAsync();
        }
        factory.Services.GetRequiredService<SiteContent>().Invalidate();
    }

    private static Dictionary<string, string?> Values(string name, string? address = null) => new()
    {
        ["Name"] = name, ["Title"] = name + " Real Estate | Beautiful Day Realty", ["MetaDescription"] = "About " + name + ".",
        ["Headline"] = "Life in " + name, ["HeroLine"] = "A short introduction.", ["Body"] = "", ["HeroMediaId"] = "", ["CardMediaId"] = "",
        ["PhotoLocationConfirmed"] = null, ["Published"] = "on", ["Address"] = address,
    };

    private async Task<HttpResponseMessage> SaveAsync(string slug, Dictionary<string, string?> values) =>
        await (await admin).SubmitAsync("/admin/communities/" + slug, "community-edit", values);

    private async Task GiveCardPhotosAsync(params string[] slugs)
    {
        foreach (var slug in slugs)
        {
            var id = (await factory.AddPortraitAsync(MediaSource.OwnerSupplied, "A bayou scene")).Id;
            await factory.UpdatePageAsync("community-" + slug, p => p.CardMediaId = id);
        }
    }

    [Fact]
    public async Task Renaming_moves_the_page_to_the_new_address_and_the_old_address_redirects_with_the_query()
    {
        await ResetAsync();
        Assert.Equal(HttpStatusCode.Redirect, (await SaveAsync("houma", Values("Terrebonne Parish"))).StatusCode);
        var client = NoRedirect();
        var page = await client.GetAsync("/communities/terrebonne-parish");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var doc = await AdminSession.ParseAsync(page);
        Assert.EndsWith("/communities/terrebonne-parish", doc.QuerySelector("link[rel=canonical]")!.GetAttribute("href"));

        var moved = await client.GetAsync("/communities/houma?x=1");
        Assert.Equal(HttpStatusCode.MovedPermanently, moved.StatusCode);
        Assert.Equal("/communities/terrebonne-parish?x=1", moved.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.MovedPermanently, (await client.GetAsync("/communities/houma/")).StatusCode);

        var services = factory.Services;
        var entries = await SiteMap.BuildAsync(services.GetRequiredService<IConfiguration>()["Site:CanonicalOrigin"], services.GetRequiredService<SiteContent>(), services.GetRequiredService<ILiveRoutes>());
        Assert.Contains(entries, e => e.Path == "/communities/terrebonne-parish");
        Assert.DoesNotContain(entries, e => e.Path == "/communities/houma");

        var index = await factory.GetDocAsync("/communities");
        Assert.Contains(index.QuerySelectorAll("li.tile a.tile__link"), a => a.GetAttribute("href") == "/communities/terrebonne-parish");
        Assert.DoesNotContain(index.QuerySelectorAll("a"), a => a.GetAttribute("href") == "/communities/houma");
        var home = await factory.GetDocAsync("/");
        Assert.Contains(home.QuerySelectorAll("li.tile a.tile__link"), a => a.GetAttribute("href") == "/communities/terrebonne-parish");
        await ResetAsync();
    }

    [Fact]
    public async Task A_chain_of_changes_sends_every_old_address_straight_to_the_newest()
    {
        await ResetAsync();
        await SaveAsync("houma", Values("Houma", "bayou-country"));
        await SaveAsync("houma", Values("Houma", "terrebonne"));
        var client = NoRedirect();
        foreach (var old in new[] { "houma", "bayou-country" })
        {
            var response = await client.GetAsync("/communities/" + old);
            Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
            Assert.Equal("/communities/terrebonne", response.Headers.Location!.OriginalString);
        }
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/communities/terrebonne")).StatusCode);
        // The address does not follow later name edits.
        await SaveAsync("houma", Values("Something Else", "terrebonne"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/communities/terrebonne")).StatusCode);
        await ResetAsync();
    }

    [Fact]
    public async Task A_hidden_communitys_addresses_are_404()
    {
        await ResetAsync();
        await SaveAsync("houma", Values("Terrebonne Parish"));
        await factory.UpdatePageAsync("community-houma", p => p.Published = false);
        var client = NoRedirect();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/communities/houma")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/communities/terrebonne-parish")).StatusCode);
        await ResetAsync();
    }

    [Fact]
    public async Task The_address_form_stores_the_address_records_the_old_one_and_a_blank_uses_the_name()
    {
        await ResetAsync();
        await SaveAsync("houma", Values("Houma", "Terrebonne Parish"));
        await using (var db = await DbAsync())
        {
            Assert.Equal("terrebonne-parish", (await db.ContentBlocks.SingleAsync(b => b.Key == "community-houma.address")).Text);
            Assert.Equal("houma", (await db.ContentBlocks.SingleAsync(b => b.Key == "community-houma.old-addresses")).Text);
        }
        await SaveAsync("houma", Values("Houma Area", ""));
        await using (var db = await DbAsync()) Assert.Equal("houma-area", (await db.ContentBlocks.SingleAsync(b => b.Key == "community-houma.address")).Text);
        var edit = await (await admin).GetDocAsync("/admin/communities/houma");
        Assert.Equal("houma-area", edit.QuerySelector("#Address")!.GetAttribute("value"));
        Assert.Contains("/communities/terrebonne-parish", edit.QuerySelector("main")!.TextContent);
        var index = await (await admin).GetDocAsync("/admin/communities");
        Assert.Equal("Web address", index.QuerySelectorAll("thead th")[1].TextContent.Trim());
        Assert.Contains("/communities/houma-area", index.QuerySelector("tbody")!.TextContent);
        await ResetAsync();
    }

    [Fact]
    public async Task Another_communitys_address_old_address_or_id_is_refused_and_nothing_is_saved()
    {
        await ResetAsync();
        await SaveAsync("thibodaux", Values("Thibodaux", "the-big-city"));
        foreach (var taken in new[] { "thibodaux", "the-big-city" })
        {
            var refused = await SaveAsync("houma", Values("Houma Changed", taken));
            Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
            Assert.Contains($"Another community uses or used the address /communities/{taken}. Choose a different one.", await refused.Content.ReadAsStringAsync());
        }
        // thibodaux's earlier address (its id) is also taken.
        var oldOne = await SaveAsync("houma", Values("Houma Changed", "thibodaux"));
        Assert.Equal(HttpStatusCode.OK, oldOne.StatusCode);
        await using (var db = await DbAsync())
        {
            Assert.Equal("Houma", (await db.ContentBlocks.SingleAsync(b => b.Key == "community-houma.name")).Text);
            Assert.False(await db.ContentBlocks.AnyAsync(b => b.Key == "community-houma.address"));
        }
        var empty = await SaveAsync("houma", Values("!!!", ""));
        Assert.Contains("Enter a web address using letters or numbers, for example terrebonne-parish.", await empty.Content.ReadAsStringAsync());
        var tooLong = await SaveAsync("houma", Values("Houma", new string('a', 61)));
        Assert.Contains("The web address must be 60 characters or fewer.", await tooLong.Content.ReadAsStringAsync());
        await ResetAsync();
    }

    [Fact]
    public async Task The_home_section_form_saves_both_blocks_and_refuses_bad_values()
    {
        await ResetAsync();
        var saved = await (await admin).SubmitAsync("/admin/communities", "community-region", new() { ["Columns"] = "4", ["Cards"] = "text", ["RegionMediaId"] = "" });
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        await using (var db = await DbAsync())
        {
            Assert.Equal("4", (await db.ContentBlocks.SingleAsync(b => b.Key == "community-home.columns")).Text);
            Assert.Equal("text", (await db.ContentBlocks.SingleAsync(b => b.Key == "community-home.cards")).Text);
        }
        var badColumns = await (await admin).SubmitAsync("/admin/communities", "community-region", new() { ["Columns"] = "7", ["Cards"] = "text", ["RegionMediaId"] = "" });
        Assert.Contains("Choose 2, 3 or 4.", await badColumns.Content.ReadAsStringAsync());
        var badCards = await (await admin).SubmitAsync("/admin/communities", "community-region", new() { ["Columns"] = "2", ["Cards"] = "mosaic", ["RegionMediaId"] = "" });
        Assert.Contains("Choose one of the card styles.", await badCards.Content.ReadAsStringAsync());
        await using (var db = await DbAsync()) Assert.Equal("4", (await db.ContentBlocks.SingleAsync(b => b.Key == "community-home.columns")).Text);
        // A post that leaves the layout out keeps what is stored.
        await (await admin).SubmitAsync("/admin/communities", "community-region", new() { ["RegionMediaId"] = "" });
        await using (var db = await DbAsync()) Assert.Equal("text", (await db.ContentBlocks.SingleAsync(b => b.Key == "community-home.cards")).Text);
        var doc = await (await admin).GetDocAsync("/admin/communities");
        Assert.Equal("4", doc.QuerySelector("#Columns option[selected]")!.GetAttribute("value"));
        Assert.Equal("text", doc.QuerySelector("#Cards option[selected]")!.GetAttribute("value"));
        await ResetAsync();
    }

    [Fact]
    public async Task The_generic_admin_lists_show_no_community_home_rows()
    {
        await ResetAsync();
        await SetBlockAsync("community-home.columns", "2");
        var pages = await (await admin).GetDocAsync("/admin/pages");
        Assert.DoesNotContain(pages.QuerySelectorAll("tbody th a"), a => a.TextContent.StartsWith("community-"));
        var content = await (await admin).GetDocAsync("/admin/content");
        Assert.DoesNotContain(content.QuerySelectorAll("ul.group-list a"), a => a.GetAttribute("href")!.Contains("community-"));
        await ResetAsync();
    }

    [Theory]
    [InlineData("2", "tile-grid tile-grid--2")]
    [InlineData("4", "tile-grid tile-grid--4")]
    [InlineData("3", "tile-grid")]
    [InlineData("garbage", "tile-grid")]
    public async Task Cards_in_a_row_adds_a_grid_class_on_the_home_band_and_the_index(string columns, string expectedClass)
    {
        await ResetAsync();
        await SetBlockAsync("community-home.columns", columns);
        var home = await factory.GetDocAsync("/");
        Assert.Equal(expectedClass, home.QuerySelector("section.surface-ink ul")!.GetAttribute("class"));
        var index = await factory.GetDocAsync("/communities");
        Assert.Equal(expectedClass, index.QuerySelector("main ul.tile-grid")!.GetAttribute("class"));
        await ResetAsync();
    }

    [Fact]
    public async Task Photo_cards_need_every_community_to_have_a_photograph_and_keep_the_explore_all_link()
    {
        await ResetAsync();
        await SetBlockAsync("community-home.cards", "photos");
        await GiveCardPhotosAsync("houma", "bayou-cane");
        var incomplete = await factory.GetDocAsync("/");
        Assert.Equal(3, incomplete.QuerySelectorAll("section.surface-ink li.tile--text").Length);
        Assert.Empty(incomplete.QuerySelectorAll("section.surface-ink img"));

        await GiveCardPhotosAsync("thibodaux");
        var complete = await factory.GetDocAsync("/");
        var band = Assert.Single(complete.QuerySelectorAll("section.surface-ink"));
        Assert.Equal(3, band.QuerySelectorAll("li.tile img.tile__media").Length);
        Assert.Empty(band.QuerySelectorAll("li.tile--text"));
        Assert.Contains(band.QuerySelectorAll("a"), a => a.TextContent.Contains("Explore all communities"));
        await ResetAsync();
    }

    [Fact]
    public async Task Text_cards_stay_text_even_when_a_region_photograph_and_card_photographs_are_set()
    {
        await ResetAsync();
        await GiveCardPhotosAsync("houma", "bayou-cane", "thibodaux");
        var region = (await factory.AddPortraitAsync(MediaSource.OwnerSupplied, "A bayou scene")).Id;
        await factory.UpdatePageAsync("communities", p => p.CardMediaId = region);
        // Absent layout is the featured style: photo tiles and the region tile.
        Assert.Equal(3, (await factory.GetDocAsync("/")).QuerySelectorAll("section.surface-ink img").Length);
        await SetBlockAsync("community-home.cards", "text");
        var home = await factory.GetDocAsync("/");
        Assert.Equal(3, home.QuerySelectorAll("section.surface-ink li.tile--text").Length);
        Assert.Empty(home.QuerySelectorAll("section.surface-ink img"));
        await ResetAsync();
    }

    [Fact]
    public async Task The_featured_style_ignores_cards_in_a_row_while_the_region_tile_shows()
    {
        await ResetAsync();
        await GiveCardPhotosAsync("houma", "bayou-cane", "thibodaux");
        var region = (await factory.AddPortraitAsync(MediaSource.OwnerSupplied, "A bayou scene")).Id;
        await factory.UpdatePageAsync("communities", p => p.CardMediaId = region);
        await SetBlockAsync("community-home.columns", "4");
        Assert.Equal("tile-grid", (await factory.GetDocAsync("/")).QuerySelector("section.surface-ink ul")!.GetAttribute("class"));
        await ResetAsync();
    }

    [Fact]
    public void Both_stylesheets_style_the_two_and_four_column_grids_and_pin_the_link_to_the_bottom_of_the_card()
    {
        foreach (var relative in new[] { "site.css", "themes/signature.css" })
        {
            var text = File.ReadAllText(RepoRoot.Combine(["src", "BeautifulDay.Web", "wwwroot", "css", .. relative.Split('/')]));
            Assert.Contains("tile-grid--2", text);
            Assert.Contains("tile-grid--4", text);
            Assert.Matches(@"\.tile__link \{[^}]*margin-top: auto", text);
        }
    }
}
