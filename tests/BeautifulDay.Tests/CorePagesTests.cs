using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace BeautifulDay.Tests;

internal static class Spec
{
    public static readonly string[] Routes =
    [
        "/", "/buy", "/sell", "/relocate", "/rentals", "/contact", "/home-valuation", "/showing", "/relocation-guide", "/privacy", "/accessibility",
    ];

    public static string KeyOf(string route) => route == "/" ? "home" : route.TrimStart('/');

    public static string Norm(string s) => Regex.Replace(s, @"\s+", " ").Trim();

    private static string SpecText => Norm(File.ReadAllText(RepoRoot.Combine("docs", "beautiful-day-handoff", "DESIGN_SPEC.md")));

    public static bool InSpec(string text) => SpecText.Contains(Norm(text), StringComparison.Ordinal);

    /// <summary>Section 10: route -> (title, description).</summary>
    public static Dictionary<string, (string Title, string Description)> Seo()
    {
        var text = File.ReadAllText(RepoRoot.Combine("docs", "beautiful-day-handoff", "DESIGN_SPEC.md"));
        var map = new Dictionary<string, (string, string)>();
        foreach (Match m in Regex.Matches(text, @"- `(/[^`]*)` — Title: (.+)\r?\n\s+- Description: (.+)"))
        {
            map[m.Groups[1].Value] = (m.Groups[2].Value.Trim(), m.Groups[3].Value.Trim());
        }
        return map;
    }

    public static Dictionary<string, string> SeedBlocks()
    {
        var seed = Seeder.LoadContent();
        return seed.Blocks;
    }

    /// <summary>Seeded keys the owner's homepage corrections changed or added (DESIGN_DECISIONS.md V-1); they are not verbatim spec copy.</summary>
    public static readonly IReadOnlySet<string> V1Exceptions = new HashSet<string>
    {
        "home.1.eyebrow", "home.1.headline", "home.1.body", "home.2.line",
        "home.3.buy.title", "home.3.buy.text", "home.3.buy.link", "home.3.sell.title", "home.3.sell.text", "home.3.sell.link",
        "home.3.relocate.title", "home.3.relocate.text", "home.3.relocate.link",
        // S4 (S4_TEAM_DESIGN.md 3.4): eyebrows from the visual reference, and the home.5 and our-team headings set on two lines.
        "home.4.eyebrow", "home.5.eyebrow", "our-team.1.eyebrow",
        // V3 (V3_IMPLEMENTATION_PLAN.md 3.4): the reference wording for the home page.
        "home.3.eyebrow", "home.3.headline", "home.3.rentals.title", "home.3.rentals.text", "home.3.rentals.link", "home.4.headline", "home.6.eyebrow", "home.6.headline", "community-west-end.1.body", "home.6.link", "home.6.region.title", "home.6.region.link", "home.7.eyebrow", "home.7.headline", "home.9.headline", "home.9.body",
        "privacy.body", // replaced by content-7 (the draft policy)
        // S6 (S6_LEAD_CAPTURE_DESIGN.md 4): form, thank-you, acknowledgement and error copy written for the slice; the spec has none.
        "contact.form.headline", "home-valuation.form.headline", "showing.form.headline", "relocation-guide.form.headline", "form.required.note", "form.consent", "form.error.save", "form.error.expired", "thanks.headline", "thanks.contact.body", "thanks.valuation.body", "thanks.showing.body", "thanks.relocation-guide.body", "thanks.agent.body", "formerror.headline", "formerror.body", "ack.subject", "ack.body",
    };

    public static string MainText(IHtmlDocument doc) => Norm(doc.QuerySelector("main")!.TextContent);

    public static string PageText(IHtmlDocument doc) => Norm(doc.Body!.TextContent);

    public static TheoryData<string> RouteData()
    {
        var d = new TheoryData<string>();
        foreach (var r in Routes) d.Add(r);
        return d;
    }
}

public class SeedCopyTests
{
    [Fact]
    public void Every_seeded_block_that_is_spec_copy_appears_word_for_word_in_the_spec()
    {
        foreach (var (key, text) in Spec.SeedBlocks())
        {
            if (key.StartsWith("notfound.") || key.StartsWith("error.")) continue; // functional text, no spec copy exists
            if (key.StartsWith("home.quick.")) continue; // S12b: the quick links wording is the architect's (S12b_QUICK_LINKS_DESIGN.md section 4)
            if (key.StartsWith("notice.")) continue; // S9: the storm pointer wording is the architect's (S9_SITE_NOTICE_DESIGN.md section 3)
            if (key.StartsWith("guide")) continue; // S7: the guide texts are the architect's drafts (S7_GUIDES_DESIGN.md section 9), reviewed by the owner before publication
            if (Spec.V1Exceptions.Contains(key)) continue; // owner-approved corrections of 2026-12-08, DESIGN_DECISIONS.md V-1
            Assert.True(Spec.InSpec(text), $"{key} is not verbatim from the spec: {text}");
        }
        foreach (var faq in Seeder.LoadContent().Faqs.Where(f => f.PageKey == "sell")) // the buy, relocate and rentals starters (faq-2) are drafts for the broker
        {
            Assert.True(Spec.InSpec(faq.Question) && Spec.InSpec(faq.Answer), "FAQ not verbatim: " + faq.Question);
        }
    }

    [Fact]
    public void Seed_applies_the_two_documented_exceptions()
    {
        var blocks = Spec.SeedBlocks();
        Assert.StartsWith("## What we collect", blocks["privacy.body"]); // the S6 draft (content-7); the old one-sentence text is only the update set's "from"
        Assert.DoesNotContain("form.panel.body", blocks.Keys); // NapBlock renders the name and address
        Assert.DoesNotContain(blocks.Values, v => v.Contains("210 Edith"));
    }

    [Fact]
    public void Seed_has_the_headline_and_body_for_every_section_in_scope()
    {
        var blocks = Spec.SeedBlocks();
        foreach (var key in new[] { "home.1", "home.4", "home.9", "buy.1", "buy.2", "buy.3", "buy.4",
                     "sell.1", "sell.2", "relocate.1", "relocate.2", "relocate.3", "rentals.1", "rentals.2",
                     "contact.1", "home-valuation.1", "showing.1", "relocation-guide.1" })
        {
            Assert.Contains(key + ".headline", blocks.Keys);
            Assert.Contains(key + ".body", blocks.Keys);
        }
        Assert.Contains("home.3.headline", blocks.Keys);
        foreach (var key in new[] { "home.5", "home.6", "home.7" }) Assert.Contains(key + ".headline", blocks.Keys);
        Assert.DoesNotContain("home.8.headline", blocks.Keys);
        Assert.Contains("form.panel.headline", blocks.Keys);
        Assert.Contains("privacy.headline", blocks.Keys);
        Assert.Contains("accessibility.body", blocks.Keys);
        var faqs = Seeder.LoadContent().Faqs;
        Assert.Single(faqs, f => f.PageKey == "sell");
        Assert.All(faqs, f => Assert.Contains(f.PageKey, BeautifulDay.Web.Components.Admin.FaqEdit.PageKeys));
        foreach (var page in new[] { "buy", "relocate", "rentals" }) Assert.Equal(3, faqs.Count(f => f.PageKey == page));
    }
}

public class CorePagesTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    public static TheoryData<string> AllRoutes => Spec.RouteData();

    [Theory, MemberData(nameof(AllRoutes))]
    public async Task Route_returns_200_with_the_specs_title_and_description(string route)
    {
        var response = await factory.CreateSiteClient().GetAsync(route);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var (title, description) = Spec.Seo()[route];
        var doc = await factory.GetDocAsync(route);
        Assert.Equal(title, doc.Title);
        Assert.Equal(description, doc.QuerySelector("meta[name=description]")!.GetAttribute("content"));
    }

    [Theory, MemberData(nameof(AllRoutes))]
    public async Task Rendered_headline_and_body_equal_the_seeded_spec_copy(string route)
    {
        var key = Spec.KeyOf(route);
        var doc = await factory.GetDocAsync(route);
        var text = Spec.MainText(doc);
        var expected = Spec.SeedBlocks()
            .Where(b => b.Key.StartsWith(key + ".") && !b.Key.StartsWith("home.quick.") && !(key == "home" && Regex.IsMatch(b.Key, @"^home\.[4-8]\.")))
            .ToList();
        if (route is "/contact" or "/home-valuation" or "/showing" or "/relocation-guide") expected.Add(new("form.panel.headline", Spec.SeedBlocks()["form.panel.headline"]));
        Assert.NotEmpty(expected);
        foreach (var (blockKey, blockText) in expected)
        {
            if (blockKey == "privacy.body")
            {
                // Headings and links are marks in the block; the rendered page shows them as elements.
                var plain = Regex.Replace(Regex.Replace(blockText, @"(?m)^## ", ""), @"\[([^\]]*)\]\([^)]*\)", "$1");
                Assert.Contains(Regex.Replace(plain, @"\s+", ""), Regex.Replace(text, @"\s+", ""), StringComparison.Ordinal);
                continue;
            }
            Assert.True(text.Contains(Spec.Norm(blockText), StringComparison.Ordinal), $"{route}: {blockKey} not rendered: {blockText}");
        }
        if (route == "/sell")
        {
            var faq = Seeder.LoadContent().Faqs.Single(f => f.PageKey == "sell");
            Assert.Contains(Spec.Norm(faq.Question), text);
            Assert.Contains(Spec.Norm(faq.Answer), text);
        }
    }

    [Theory, MemberData(nameof(AllRoutes))]
    public async Task One_h1_ordered_headings_landmarks_and_breadcrumbs(string route)
    {
        var doc = await factory.GetDocAsync(route);
        Assert.Single(doc.QuerySelectorAll("h1"));
        var level = 0;
        foreach (var h in doc.QuerySelectorAll("h1,h2,h3,h4,h5,h6"))
        {
            var n = h.LocalName[1] - '0';
            Assert.True(n <= level + 1, $"{route}: {h.LocalName} jumps from level {level}");
            level = n;
        }
        Assert.Single(doc.QuerySelectorAll("header"));
        Assert.Single(doc.QuerySelectorAll("main"));
        Assert.Single(doc.QuerySelectorAll("footer"));
        var crumbs = doc.QuerySelector("main nav[aria-label=Breadcrumb] ol");
        if (route == "/") Assert.Null(crumbs);
        else
        {
            Assert.NotNull(crumbs);
            Assert.Equal("/", crumbs!.QuerySelector("li a")!.GetAttribute("href"));
            Assert.Equal("page", crumbs.QuerySelector("[aria-current]")!.GetAttribute("aria-current"));
        }
    }

    [Theory, MemberData(nameof(AllRoutes))]
    public async Task No_number_phone_or_email_on_a_fresh_database(string route)
    {
        var doc = await factory.GetDocAsync(route);
        doc.QuerySelector(".lead-form")?.Remove();
        foreach (var script in doc.QuerySelectorAll("script").ToList()) script.Remove(); // structured data is not visible text // select options such as "Within 3 months" are form copy, not claims
        var text = Spec.PageText(doc).Replace("210 Edith St", "").Replace("70360", "");
        Assert.DoesNotMatch(@"\d", text);
        Assert.Empty(doc.QuerySelectorAll("a[href^='tel:'], a[href^='mailto:']"));
        Assert.DoesNotContain("@", text);
    }

    [Fact]
    public async Task Every_internal_link_on_every_page_returns_200()
    {
        var client = factory.CreateSiteClient();
        var seen = new HashSet<string>();
        foreach (var route in Spec.Routes)
        {
            var doc = await factory.GetDocAsync(route);
            foreach (var href in doc.QuerySelectorAll("a[href]").Select(a => a.GetAttribute("href")!).Distinct())
            {
                if (!href.StartsWith('/') || href.StartsWith("//") || !seen.Add(href)) continue;
                Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(href)).StatusCode);
            }
        }
        Assert.Contains("/contact?interest=rentals", seen);
        Assert.Contains("/relocation-guide", seen);
    }

    [Fact]
    public async Task Home_on_a_fresh_database_shows_sections_1_2_3_and_9_only()
    {
        var doc = await factory.GetDocAsync("/");
        var text = Spec.PageText(doc);
        foreach (var banned in new[] { "Meet Karly", "Karly", "Angela", "Sarah", "West End", "In our clients", "Good to know before you move",
                     "Real people. Real connections.", "Life in South Louisiana", "Draft, not public" })
        {
            Assert.DoesNotContain(banned, text);
        }
        var h2s = doc.QuerySelectorAll("main h2").Select(h => h.TextContent.Trim()).ToArray();
        var b = Spec.SeedBlocks();
        Assert.Equal(new[] { Spec.Norm(b["home.quick.headline"]), Spec.Norm(b["home.3.headline"]), Spec.Norm(b["home.6.headline"]), Spec.Norm(b["home.9.headline"]) }, h2s.Select(Spec.Norm).ToArray()); // plus the communities band (S5)
        Assert.Equal(4, doc.QuerySelectorAll("main .tile:not(.tile--text)").Length);
    }

    [Fact]
    public async Task Ctas_follow_the_specs_labels_and_targets_and_omit_unbuilt_routes()
    {
        string[] Links(IHtmlDocument d) => d.QuerySelectorAll("main a").Select(a => $"{Spec.Norm(a.TextContent)}>{a.GetAttribute("href")}").ToArray();
        Assert.Contains("Explore properties>/buy", Links(await factory.GetDocAsync("/")));
        Assert.Contains("Explore rentals →>/rentals", Links(await factory.GetDocAsync("/")));
        Assert.Contains("Let’s talk →>/contact", Links(await factory.GetDocAsync("/")));
        var buy = Links(await factory.GetDocAsync("/buy"));
        Assert.Contains("Request a Showing>/showing", buy);
        Assert.Contains("Contact an Agent>/contact", buy);
        Assert.DoesNotContain(buy, l => l.Contains("Search Homes") || l.Contains("/guides"));
        var sell = Links(await factory.GetDocAsync("/sell"));
        Assert.Contains("Request a Home Valuation>/home-valuation", sell);
        Assert.Contains("Request a Valuation>/home-valuation", sell);
        Assert.Contains("Talk With Us>/contact", sell);
        var relocate = Links(await factory.GetDocAsync("/relocate"));
        Assert.Contains("Request the Relocation Guide>/relocation-guide", relocate);
        Assert.Contains("Contact Us>/contact", relocate);
        Assert.Contains(relocate, l => l.EndsWith(">/communities")); // S5: Explore Communities is live on a fresh database
        var rentals = Links(await factory.GetDocAsync("/rentals"));
        Assert.Contains("Ask About Rentals>/contact?interest=rentals", rentals);
        Assert.Contains("Send an Inquiry>/contact?interest=rentals", rentals);
        Assert.Contains("Contact Us>/contact", Links(await factory.GetDocAsync("/accessibility")));
        foreach (var route in Spec.Routes)
        {
            var all = Links(await factory.GetDocAsync(route));
            Assert.DoesNotContain(all, l => l.Contains("Search Homes") || l.EndsWith(">/guides") || l.EndsWith(">/our-team"));
        }
    }

    [Fact]
    public async Task Sell_faq_is_a_details_element_with_the_seeded_question_published()
    {
        var doc = await factory.GetDocAsync("/sell");
        var faq = Assert.Single(doc.QuerySelectorAll("main details.faq"));
        Assert.Equal(Seeder.LoadContent().Faqs.Single(f => f.PageKey == "sell").Question, faq.QuerySelector("summary")!.TextContent.Trim());
    }

    [Fact]
    public async Task Steps_render_a_numbered_list_when_the_block_contains_one()
    {
        var original = Spec.SeedBlocks()["buy.2.body"];
        try
        {
            await factory.UpdateBlockAsync("buy.2.body", "1. Discuss your goals\n2. Explore properties");
            var doc = await factory.GetDocAsync("/buy");
            Assert.Equal(2, doc.QuerySelectorAll("main .steps ol > li").Length);
        }
        finally
        {
            await factory.UpdateBlockAsync("buy.2.body", original);
        }
    }

    [Fact]
    public async Task Contact_panel_shows_the_address_and_phone_hours_only_when_verified()
    {
        await factory.UpdateSettingsAsync(s => { s.Phone = "555-0100"; s.PhoneVerified = false; s.HoursText = "Weekdays by appointment"; });
        var doc = await factory.GetDocAsync("/contact");
        var panel = doc.QuerySelector("main .contact-panel")!;
        Assert.Contains("210 Edith St", panel.TextContent);
        Assert.Contains("Houma, LA 70360", panel.TextContent);
        Assert.Empty(panel.QuerySelectorAll("a[href^='tel:']"));
        await factory.UpdateSettingsAsync(s => s.PhoneVerified = true);
        panel = (await factory.GetDocAsync("/contact")).QuerySelector("main .contact-panel")!;
        Assert.NotEmpty(panel.QuerySelectorAll("a[href^='tel:']"));
        await factory.UpdateSettingsAsync(s => { s.Phone = ""; s.PhoneVerified = false; s.HoursText = ""; });
    }

    [Fact]
    public async Task Request_pages_show_intro_form_and_panel()
    {
        foreach (var route in new[] { "/contact", "/home-valuation", "/showing", "/relocation-guide" })
        {
            var doc = await factory.GetDocAsync(route);
            Assert.Single(doc.QuerySelectorAll("main form.lead-form, main .lead-form form"));
            Assert.Equal(Spec.SeedBlocks()["form.panel.headline"], doc.QuerySelector("main .contact-panel h2")!.TextContent.Trim());
        }
    }
}

public class ServicePageUnpublishTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    [Fact]
    public async Task Unpublishing_a_service_page_removes_it_from_nav_footer_and_home_and_returns_404()
    {
        var before = await factory.GetDocAsync("/");
        Assert.Contains(before.QuerySelectorAll("main .tile a"), a => a.GetAttribute("href") == "/rentals");
        Assert.Equal(4, before.QuerySelectorAll("main .tile:not(.tile--text)").Length); // Rentals is the fourth service card (V3-R1)
        await factory.UpdatePageAsync("rentals", p => p.Published = false);
        try
        {
            var response = await factory.CreateSiteClient().GetAsync("/rentals");
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var gone = await factory.GetDocAsync("/rentals");
            Assert.Equal("Page not found", gone.QuerySelector("h1")!.TextContent.Trim());
            var home = await factory.GetDocAsync("/");
            Assert.DoesNotContain(home.QuerySelectorAll("a[href]"), a => a.GetAttribute("href") == "/rentals");
            Assert.Equal(3, home.QuerySelectorAll("main .tile:not(.tile--text)").Length);
            Assert.Equal(HttpStatusCode.OK, (await factory.CreateSiteClient().GetAsync("/buy")).StatusCode);
        }
        finally
        {
            await factory.UpdatePageAsync("rentals", p => p.Published = true);
        }
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateSiteClient().GetAsync("/rentals")).StatusCode);
    }
}

public class DraftPreviewTests(DraftsSiteFactory factory) : IClassFixture<DraftsSiteFactory>
{
    [Fact]
    public async Task With_ShowDrafts_in_development_home_shows_sections_4_to_8_marked_as_drafts()
    {
        var doc = await factory.GetDocAsync("/");
        var b = Spec.SeedBlocks();
        var markers = doc.QuerySelectorAll("main .draft-marker");
        Assert.Equal(3, markers.Length); // the communities band (S5) is live, so it is no draft
        Assert.All(markers, m => Assert.Equal("Draft, not public", m.TextContent.Trim()));
        var text = Spec.MainText(doc);
        foreach (var n in new[] { "home.4.headline", "home.4.body", "home.5.headline", "home.7.headline" })
        {
            Assert.Contains(Spec.Norm(b[n]), text);
        }
        Assert.Single(doc.QuerySelectorAll("h1"));
    }

    [Theory]
    [InlineData("Production", "true", false)]
    [InlineData("Staging", "true", false)]
    [InlineData("Development", "true", true)]
    [InlineData("Development", null, false)]
    [InlineData("Development", "false", false)]
    public void ShowDrafts_applies_only_in_development(string environment, string? value, bool expected)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(value is null ? [] : new Dictionary<string, string?> { ["Content:ShowDrafts"] = value }).Build();
        var env = new FakeEnv(environment);
        Assert.Equal(expected, new DraftPreview(env, config).Enabled);
    }

    private sealed class FakeEnv(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = "";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}

public class SafeTextTests
{
    [Fact]
    public void Script_typed_into_a_block_renders_as_text()
    {
        var html = SafeText.ToHtml("<script>alert(1)</script> hello & <b>bold</b>");
        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("<b>", html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
        Assert.Contains("&amp;", html);
    }

    [Fact]
    public void Attribute_breakout_and_event_handlers_stay_text()
    {
        var html = SafeText.ToHtml("[x](/a\" onmouseover=\"alert(1))  <img src=x onerror=alert(1)>");
        Assert.DoesNotContain("<img", html);
        Assert.DoesNotContain("\" onmouseover", html);
    }

    [Theory]
    [InlineData("[go](javascript:alert(1))")]
    [InlineData("[go](data:text/html,x)")]
    [InlineData("[go](//evil.test/x)")]
    [InlineData("[go](http://insecure.test/)")]
    public void Unsafe_link_targets_leave_only_the_label(string input)
    {
        var html = SafeText.ToHtml(input);
        Assert.DoesNotContain("<a", html);
        Assert.Contains("go", html);
    }

    [Fact]
    public void Allowed_marks_produce_the_closed_tag_set()
    {
        Assert.Equal("<p>One <strong>two</strong></p><p>Three<br />four</p>", SafeText.ToHtml("One **two**\n\nThree\nfour"));
        Assert.Equal("<ul><li>a</li><li>b</li></ul>", SafeText.ToHtml("- a\n- b"));
        Assert.Equal("<ol><li>a</li><li>b</li></ol>", SafeText.ToHtml("1. a\n2. b"));
        Assert.Equal("<h3>Title</h3><p>x</p>", SafeText.ToHtml("## Title\n\nx"));
        Assert.Equal("<p><a href=\"/buy\">Buy</a></p>", SafeText.ToHtml("[Buy](/buy)"));
        Assert.Equal("<p><a href=\"https://example.test/a?b=1&amp;c=2\" rel=\"noopener noreferrer\">Ex</a></p>", SafeText.ToHtml("[Ex](https://example.test/a?b=1&c=2)"));
        Assert.Equal("", SafeText.ToHtml("  "));
        Assert.Equal("", SafeText.ToHtml(null));
    }

    [Fact]
    public void Typographic_apostrophes_survive_unchanged()
    {
        Assert.Equal("<p>Let’s talk</p>", SafeText.ToHtml("Let’s talk"));
    }
}
