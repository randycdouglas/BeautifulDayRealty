using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Components.Admin;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

/// <summary>S12b: the shared QuickLinks component on the home page, in both themes (the component has no theme override, so one test covers both).</summary>
public class QuickLinksTests(FullSiteFactory factory) : IClassFixture<FullSiteFactory>
{
    private static readonly string[] Keys = ["search", "showing", "valuation", "guide"];

    private async Task<IHtmlDocument> HomeAsync(string theme)
    {
        await factory.PrepareAsync();
        await factory.SetThemeAsync(theme == "classic" ? null : theme);
        return (await ThemeDocs.GetAsync(factory.CreateSiteClient(), "/")).Doc;
    }

    private async Task ResetAsync()
    {
        await factory.SetThemeAsync(null);
        await factory.UpdatePageAsync("showing", p => p.Published = true);
        foreach (var key in Keys)
        {
            await using var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
            var seeded = JsonDocument.Parse(File.ReadAllText(RepoRoot.Combine("src", "BeautifulDay.Web", "Data", "Seed", "content.json"))).RootElement.GetProperty("blocks");
            foreach (var suffix in new[] { "title", "text" })
                await factory.UpdateBlockAsync($"home.quick.{key}.{suffix}", seeded.GetProperty($"home.quick.{key}.{suffix}").GetString()!);
        }
        await factory.UpdateBlockAsync("home.quick.headline", "How can we help?");
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("signature")]
    public async Task Four_items_in_order_with_the_search_link_equal_to_the_hero_button_and_the_bar_right_after_the_hero(string theme)
    {
        try
        {
            var doc = await HomeAsync(theme);
            var nav = Assert.Single(doc.QuerySelectorAll("nav.quick-links"));
            Assert.Equal("Quick links", nav.GetAttribute("aria-label"));
            Assert.True(nav.PreviousElementSibling!.ClassList.Contains("hero"));
            Assert.Equal("How can we help?", nav.QuerySelector("h2.quick-links__title")!.TextContent.Trim());
            var links = nav.QuerySelectorAll("li.quick-link > a.quick-link__link");
            Assert.Equal(4, links.Length);
            Assert.Equal(4, nav.QuerySelectorAll("a").Length);
            Assert.Equal(new[] { "Search homes", "Request a showing", "Request a home valuation", "Request the relocation guide" },
                links.Select(a => Regex.Replace(a.TextContent, @"\s*\(property search, external site\)", "").Trim()).ToArray());
            Assert.Equal(new[] { "/showing", "/home-valuation", "/relocation-guide" }, links.Skip(1).Select(a => a.GetAttribute("href")).ToArray());

            var hero = doc.QuerySelector(".hero .actions a[rel]")!;
            Assert.Equal(hero.GetAttribute("href"), links[0].GetAttribute("href"));
            Assert.Equal("noopener noreferrer", links[0].GetAttribute("rel"));
            Assert.Contains("(property search, external site)", links[0].TextContent);
            var items = nav.QuerySelectorAll("li.quick-link");
            Assert.Equal("↗", items[0].QuerySelector(".quick-link__arrow")!.TextContent);
            Assert.All(items.Skip(1), li => Assert.Equal("→", li.QuerySelector(".quick-link__arrow")!.TextContent));
            Assert.All(nav.QuerySelectorAll(".quick-link__arrow"), a => Assert.Equal("true", a.GetAttribute("aria-hidden")));
            Assert.All(items, li => Assert.Single(li.QuerySelectorAll(".quick-link__text")));
            Assert.Empty(nav.QuerySelectorAll("[style]"));
        }
        finally { await ResetAsync(); }
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("signature")]
    public async Task Unpublishing_showing_removes_only_that_item_and_a_blank_title_removes_only_that_item(string theme)
    {
        try
        {
            await factory.PrepareAsync();
            await factory.UpdatePageAsync("showing", p => p.Published = false);
            var doc = await HomeAsync(theme);
            Assert.Equal(new[] { "Search homes", "Request a home valuation", "Request the relocation guide" },
                doc.QuerySelectorAll(".quick-link__link").Select(a => Regex.Replace(a.TextContent, @"\s*\(property search, external site\)", "").Trim()).ToArray());
            await factory.UpdatePageAsync("showing", p => p.Published = true);

            await factory.UpdateBlockAsync("home.quick.valuation.title", "");
            doc = await HomeAsync(theme);
            Assert.Equal(new[] { "/showing", "/relocation-guide" }, doc.QuerySelectorAll(".quick-link__link").Skip(1).Select(a => a.GetAttribute("href")).ToArray());
            Assert.Equal(3, doc.QuerySelectorAll("li.quick-link").Length);
        }
        finally { await ResetAsync(); }
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("signature")]
    public async Task A_blank_heading_has_no_h2_a_blank_description_has_no_paragraph_and_with_every_title_blank_there_is_no_nav(string theme)
    {
        try
        {
            await factory.PrepareAsync();
            await factory.UpdateBlockAsync("home.quick.headline", "");
            await factory.UpdateBlockAsync("home.quick.showing.text", "");
            var doc = await HomeAsync(theme);
            var nav = Assert.Single(doc.QuerySelectorAll("nav.quick-links"));
            Assert.Empty(nav.QuerySelectorAll("h2"));
            var showing = nav.QuerySelectorAll("li.quick-link")[1];
            Assert.Empty(showing.QuerySelectorAll("p"));
            Assert.Equal("→", showing.QuerySelector(".quick-link__arrow")!.TextContent);

            foreach (var key in Keys) await factory.UpdateBlockAsync($"home.quick.{key}.title", "");
            doc = await HomeAsync(theme);
            Assert.Empty(doc.QuerySelectorAll("nav.quick-links"));
            Assert.Empty(doc.QuerySelectorAll(".quick-link"));
        }
        finally { await ResetAsync(); }
    }

    [Theory]
    [InlineData("classic")]
    [InlineData("signature")]
    public async Task Without_a_search_address_there_is_no_search_item_and_no_link_to_the_search_host(string theme)
    {
        try
        {
            await factory.PrepareAsync();
            await factory.UpdateSettingsAsync(s => s.SearchBaseUrl = "");
            var doc = await HomeAsync(theme);
            var nav = Assert.Single(doc.QuerySelectorAll("nav.quick-links"));
            Assert.Equal(3, nav.QuerySelectorAll("li.quick-link").Length);
            Assert.DoesNotContain(doc.QuerySelectorAll("a"), a => (a.GetAttribute("href") ?? "").Contains("search.example.com"));
            Assert.Empty(nav.QuerySelectorAll("a[rel]"));
        }
        finally
        {
            await factory.UpdateSettingsAsync(s => s.SearchBaseUrl = "https://search.example.com");
            await ResetAsync();
        }
    }

    [Fact]
    public async Task Saving_a_new_title_in_the_admin_changes_the_home_page_and_the_editor_lists_the_nine_labelled_boxes()
    {
        try
        {
            var admin = await AdminSession.SignedInAsync(factory);
            var editor = await admin.GetDocAsync("/admin/content/home");
            var labels = editor.QuerySelectorAll("label").Select(l => Regex.Replace(l.TextContent, @"\s+", " ").Trim()).ToList();
            foreach (var key in Keys.Select(k => $"home.quick.{k}.title").Concat(["home.quick.headline"]))
                Assert.Contains(ContentGroups.Describe(key), labels);
            Assert.Equal(9, labels.Count(l => l.StartsWith("Quick links")));
            Assert.Equal("2", editor.QuerySelector("textarea[name='home.quick.search.title'], textarea#home\\.quick\\.search\\.title")?.GetAttribute("rows"));

            var response = await admin.SubmitAsync("/admin/content/home", "content", new() { ["home.quick.showing.title"] = "Ask for a showing" });
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            var doc = (await ThemeDocs.GetAsync(factory.CreateSiteClient(), "/")).Doc;
            Assert.Contains(doc.QuerySelectorAll(".quick-link__link"), a => a.TextContent.Trim() == "Ask for a showing");
        }
        finally { await ResetAsync(); }
    }
}

public class QuickLinksUnitTests
{
    private static readonly string[] AllKeys =
    [
        "home.quick.headline",
        "home.quick.search.title", "home.quick.search.text", "home.quick.showing.title", "home.quick.showing.text",
        "home.quick.valuation.title", "home.quick.valuation.text", "home.quick.guide.title", "home.quick.guide.text",
    ];

    [Fact]
    public void Describe_returns_the_nine_labels_of_the_design_exactly()
    {
        Assert.Equal(new[]
        {
            "Quick links (under the big photo) – Heading",
            "Quick links – Search homes link – Title", "Quick links – Search homes link – One-line description",
            "Quick links – Showing link – Title", "Quick links – Showing link – One-line description",
            "Quick links – Home value link – Title", "Quick links – Home value link – One-line description",
            "Quick links – Relocation guide link – Title", "Quick links – Relocation guide link – One-line description",
        }, AllKeys.Select(k => ContentGroups.Describe(k)).ToArray());
        Assert.Equal("Section 1 (top of page) – Heading", ContentGroups.Describe("home.1.headline")); // other shapes fall through
        Assert.Contains("quick links under it", ContentGroups.Areas["home"].Where);
    }

    private static JsonElement Blocks(string file) => JsonDocument.Parse(File.ReadAllText(RepoRoot.Combine("src", "BeautifulDay.Web", "Data", "Seed", file))).RootElement;

    [Fact]
    public void The_nine_keys_are_seeded_and_are_not_in_the_content_update_set()
    {
        var seed = Blocks("content.json").GetProperty("blocks");
        Assert.All(AllKeys, k => Assert.False(string.IsNullOrWhiteSpace(seed.GetProperty(k).GetString()), k));
        Assert.DoesNotContain("home.quick.", File.ReadAllText(RepoRoot.Combine("src", "BeautifulDay.Web", "Data", "Seed", "content-updates.json")));
    }

    [Fact]
    public async Task A_second_seed_run_does_not_overwrite_an_edited_quick_link_text_and_inserts_missing_keys()
    {
        using var database = new TestDatabase();
        await using (var db = database.Open())
        {
            await Seeder.SeedAsync(db, "");
            (await db.ContentBlocks.SingleAsync(b => b.Key == "home.quick.search.title")).Text = "Edited";
            db.ContentBlocks.Remove(await db.ContentBlocks.SingleAsync(b => b.Key == "home.quick.guide.text"));
            await db.SaveChangesAsync();
        }
        await using var again = database.Open();
        await Seeder.SeedAsync(again, "");
        var rows = await again.ContentBlocks.AsNoTracking().Where(b => b.Key.StartsWith("home.quick.")).ToDictionaryAsync(b => b.Key, b => b.Text);
        Assert.Equal(9, rows.Count);
        Assert.Equal("Edited", rows["home.quick.search.title"]);
        Assert.Equal("Resources to help you plan a move to South Louisiana.", rows["home.quick.guide.text"]);
    }

    [Fact]
    public void Signature_has_no_old_quick_rule_and_its_hero_has_no_nav()
    {
        var css = File.ReadAllText(RepoRoot.Combine("src", "BeautifulDay.Web", "wwwroot", "css", "themes", "signature.css"));
        Assert.DoesNotMatch(@"\.quick(?!-link)", css);
        Assert.DoesNotContain("<nav", File.ReadAllText(RepoRoot.Combine("src", "BeautifulDay.Web", "Components", "Themes", "Signature", "SignatureHero.razor")));
    }

    [Fact]
    public void The_component_has_no_inline_style_script_or_theme_override_and_the_hero_headline_wrap_rules_exist()
    {
        var razor = File.ReadAllText(RepoRoot.Combine("src", "BeautifulDay.Web", "Components", "Shared", "QuickLinks.razor"));
        Assert.DoesNotContain("style=", razor);
        Assert.DoesNotContain("<script", razor);
        var css = File.ReadAllText(RepoRoot.Combine("src", "BeautifulDay.Web", "wwwroot", "css", "themes", "signature.css"));
        Assert.Contains(".bdr-signature .hero--home .copy { max-width: none; }", css);
        Assert.Contains("text-wrap: balance", css);
    }
}
