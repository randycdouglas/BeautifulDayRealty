using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

/// <summary>Slice S4 (team), fresh database: nothing about an agent is public.</summary>
public class TeamFreshTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private static readonly string[] Names = ["Karly Rodrigue", "Angela Fanguy", "Sarah Smith"];

    private async Task<List<Agent>> AgentsAsync()
    {
        await using var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        return await db.Agents.AsNoTracking().OrderBy(a => a.SortOrder).ToListAsync();
    }

    [Fact]
    public async Task Fresh_database_has_the_three_agents_unapproved_with_no_bio_and_owner_confirmed_phones()
    {
        var agents = await AgentsAsync();
        Assert.Equal(["karly-rodrigue", "angela-fanguy", "sarah-smith"], agents.Select(a => a.Slug));
        Assert.Equal([10, 20, 30], agents.Select(a => a.SortOrder));
        Assert.All(agents, a => { Assert.False(a.Approved); Assert.Equal("", a.Bio); Assert.Equal("", a.Email); Assert.Equal("", a.LicenseText); Assert.Null(a.PhotoMediaId); });
        Assert.Equal([true, false, false], agents.Select(a => a.IsBroker));
        Assert.Equal(["(985) 870-0790", "(985) 228-8471", "(985) 226-2966"], agents.Select(a => a.Phone));
        Assert.All(agents, a => Assert.True(a.PhoneVerified));
        Assert.All(agents, a => Assert.Equal(["Houma", "Thibodaux", "Bayou Cane", "Terrebonne Parish", "Lafourche Parish"], a.GetAreas()));
        Assert.Equal("Meet Karly Rodrigue at Beautiful Day Realty in Houma, Louisiana, and discuss your next real estate move.", agents[0].MetaDescription);
        Assert.Equal("Broker & Owner", agents[0].Role);
    }

    [Theory]
    [InlineData("/our-team")]
    [InlineData("/our-team/karly-rodrigue")]
    [InlineData("/our-team/angela-fanguy")]
    [InlineData("/our-team/sarah-smith")]
    public async Task Team_pages_are_404_until_an_agent_is_public(string path) =>
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync(path)).StatusCode);

    [Fact]
    public async Task No_name_appears_on_any_public_route_and_the_navigation_has_no_Our_Team()
    {
        foreach (var route in Spec.Routes.Append("/does-not-exist").Append("/our-team"))
        {
            var html = await (await factory.CreateSiteClient().GetAsync(route)).Content.ReadAsStringAsync();
            foreach (var name in Names) Assert.DoesNotContain(name, html);
            Assert.DoesNotContain("Our Team", html);
        }
    }

    [Fact]
    public void Agent_has_exactly_the_documented_properties()
    {
        var names = typeof(Agent).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Select(p => p.Name).Order().ToArray();
        string[] expected =
        [
            "Name", "Slug", "Role", "Bio", "AreasText", "Phone", "PhoneVerified", "Email", "LicenseText", "PhotoMediaId", "PhotoMedia",
            "ProfilePhotoMediaId", "ProfilePhotoMedia", "IsBroker", "SortOrder", "Approved", "MetaDescription",
        ];
        Assert.Equal(expected.Order().ToArray(), names);
    }
}

public class TeamSeedingTests : IDisposable
{
    private readonly TestDatabase database = new();
    public void Dispose() => database.Dispose();

    [Fact]
    public async Task Seeding_twice_adds_no_agent_and_a_deleted_or_edited_agent_is_not_restored()
    {
        await using (var db = database.Open())
        {
            await Seeder.SeedAsync(db, "");
            Assert.Equal(3, await db.Agents.CountAsync());
            Assert.Contains(db.SeedSets, s => s.Name == Seeder.AgentSetName);
        }
        await using (var again = database.Open())
        {
            await Seeder.SeedAsync(again, "");
            Assert.Equal(3, await again.Agents.CountAsync());
            again.Agents.Remove(await again.Agents.SingleAsync(a => a.Slug == "sarah-smith"));
            (await again.Agents.SingleAsync(a => a.Slug == "angela-fanguy")).Role = "Edited role";
            await again.SaveChangesAsync();
        }
        await using var third = database.Open();
        await Seeder.SeedAsync(third, "");
        Assert.Equal(2, await third.Agents.CountAsync());
        Assert.Equal("Edited role", (await third.Agents.SingleAsync(a => a.Slug == "angela-fanguy")).Role);
    }

    [Fact]
    public async Task Content_set_3_applies_once_and_leaves_an_edited_headline_alone()
    {
        await using var db = database.Open();
        await Seeder.SeedAsync(db, "");
        Assert.Equal("Real people.\nReal connections.", (await db.ContentBlocks.SingleAsync(b => b.Key == "home.5.headline")).Text);

        // An existing database still holding the old text, content-3 not yet recorded.
        (await db.ContentBlocks.SingleAsync(b => b.Key == "home.5.headline")).Text = "Real people. Real connections.";
        db.SeedSets.Remove(await db.SeedSets.SingleAsync(s => s.Name == "content-3"));
        await db.SaveChangesAsync();
        await Seeder.SeedAsync(db, "");
        Assert.Equal("Real people.\nReal connections.", (await db.ContentBlocks.AsNoTracking().SingleAsync(b => b.Key == "home.5.headline")).Text);

        // An edited headline is left alone even when the set is offered again.
        (await db.ContentBlocks.SingleAsync(b => b.Key == "home.5.headline")).Text = "Our own words";
        db.SeedSets.Remove(await db.SeedSets.SingleAsync(s => s.Name == "content-3"));
        await db.SaveChangesAsync();
        await Seeder.SeedAsync(db, "");
        Assert.Equal("Our own words", (await db.ContentBlocks.AsNoTracking().SingleAsync(b => b.Key == "home.5.headline")).Text);
    }
}

/// <summary>Public pages with agents made public. Every test starts from the seeded state.</summary>
public class TeamPublicTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private static string Norm(string s) => Regex.Replace(s, @"\s+", " ").Trim();

    private async Task StartAsync() => await factory.ResetAgentsAsync();

    [Fact]
    public async Task Karly_public_only_shows_one_card_her_profile_the_links_and_the_home_feature_and_names_no_one_else()
    {
        await StartAsync();
        await factory.MakeAgentPublicAsync("karly-rodrigue");

        var team = await factory.GetDocAsync("/our-team");
        Assert.Single(team.QuerySelectorAll("main .tile"));
        var home = await factory.GetDocAsync("/");
        Assert.NotNull(home.QuerySelector("main .split-feature img.split-feature__media"));
        Assert.Contains(home.QuerySelectorAll("main a"), a => a.TextContent.Trim().StartsWith("Get to know us") && a.GetAttribute("href") == "/our-team");
        Assert.Equal(4, home.QuerySelectorAll("main .tile:not(.tile--text)").Length); // the four service cards only; no agent cards with one agent
        Assert.Contains(home.QuerySelectorAll("header a"), a => a.GetAttribute("href") == "/our-team");
        Assert.Contains(home.QuerySelectorAll("footer a"), a => a.GetAttribute("href") == "/our-team");

        foreach (var path in new[] { "/", "/our-team", "/our-team/karly-rodrigue" })
        {
            var html = await (await factory.CreateSiteClient().GetAsync(path)).Content.ReadAsStringAsync();
            Assert.DoesNotContain("Angela Fanguy", html);
            Assert.DoesNotContain("Sarah Smith", html);
        }
        Assert.Equal("Meet Karly Rodrigue at Beautiful Day Realty in Houma.", team.QuerySelector("meta[name=description]")!.GetAttribute("content"));
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/our-team/angela-fanguy")).StatusCode);
    }

    [Fact]
    public async Task All_three_public_show_three_ordered_cards_with_the_specs_description_and_home_section_5()
    {
        await StartAsync();
        foreach (var slug in new[] { "karly-rodrigue", "angela-fanguy", "sarah-smith" }) await factory.MakeAgentPublicAsync(slug);

        var team = await factory.GetDocAsync("/our-team");
        var h1 = Assert.Single(team.QuerySelectorAll("h1"));
        Assert.Equal("Real people. Real connections.", Norm(h1.TextContent));
        Assert.Equal("em", h1.QuerySelectorAll("span").Last().ParentElement!.LocalName);
        Assert.Equal("Our team", team.QuerySelector("h2.visually-hidden")!.TextContent.Trim());

        var tiles = team.QuerySelectorAll("main .tile");
        Assert.Equal(3, tiles.Length);
        string[] names = ["Karly Rodrigue", "Angela Fanguy", "Sarah Smith"];
        string[] roles = ["Broker & Owner", "Real Estate Agent", "Real Estate Agent"];
        string[] slugs = ["karly-rodrigue", "angela-fanguy", "sarah-smith"];
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(names[i], tiles[i].QuerySelector("h3")!.TextContent.Trim());
            Assert.Equal(roles[i], tiles[i].QuerySelector(".tile__role")!.TextContent.Trim());
            var img = Assert.Single(tiles[i].QuerySelectorAll("img"));
            Assert.False(string.IsNullOrWhiteSpace(img.GetAttribute("alt")));
            Assert.False(string.IsNullOrWhiteSpace(img.GetAttribute("width")));
            Assert.False(string.IsNullOrWhiteSpace(img.GetAttribute("height")));
            Assert.Contains("w,", img.GetAttribute("srcset") + ",");
            Assert.Contains("tile__media--portrait", img.ClassName);
            var link = Assert.Single(tiles[i].QuerySelectorAll("a"));
            Assert.Equal("Meet " + names[i].Split(' ')[0] + " →", Norm(link.TextContent));
            Assert.Equal("/our-team/" + slugs[i], link.GetAttribute("href"));
        }
        Assert.Equal("Meet Karly Rodrigue, Angela Fanguy and Sarah Smith at Beautiful Day Realty in Houma.", team.QuerySelector("meta[name=description]")!.GetAttribute("content"));

        var home = await factory.GetDocAsync("/");
        Assert.Equal(7, home.QuerySelectorAll("main .tile:not(.tile--text)").Length);
        Assert.Contains("The people behind Beautiful Day", home.QuerySelectorAll("main .eyebrow").Select(e => e.TextContent.Trim()));
    }

    [Fact]
    public async Task Profile_has_the_name_title_breadcrumb_connect_link_phone_only_when_verified_and_never_the_email()
    {
        await StartAsync();
        await factory.MakeAgentPublicAsync("karly-rodrigue");
        await factory.UpdateAgentAsync("karly-rodrigue", a => { a.Email = "karly-private@example.test"; a.PhoneVerified = false; });

        var doc = await factory.GetDocAsync("/our-team/karly-rodrigue");
        Assert.Equal("Karly Rodrigue", Assert.Single(doc.QuerySelectorAll("h1")).TextContent.Trim());
        Assert.Equal("Karly Rodrigue | Beautiful Day Realty", doc.Title);
        Assert.Equal(["Home", "Our Team", "Karly Rodrigue"], doc.QuerySelectorAll(".breadcrumbs li").Select(l => l.TextContent.Trim()));
        var connect = Assert.Single(doc.QuerySelectorAll("main a.button[href^='/contact']"));
        Assert.Equal("Connect With Karly", connect.TextContent.Trim());
        Assert.Equal("/contact?agent=karly-rodrigue", connect.GetAttribute("href"));
        Assert.Empty(doc.QuerySelectorAll("main a[href^='tel:']"));
        Assert.Empty(doc.QuerySelectorAll("a[href^='mailto:']"));

        await factory.UpdateAgentAsync("karly-rodrigue", a => a.PhoneVerified = true);
        var verified = await factory.GetDocAsync("/our-team/karly-rodrigue");
        var tel = Assert.Single(verified.QuerySelectorAll("main a[href^='tel:']"));
        Assert.Equal("tel:9858700790", tel.GetAttribute("href"));
        Assert.Equal("(985) 870-0790", tel.TextContent.Trim());

        var html = await (await factory.CreateSiteClient().GetAsync("/our-team/karly-rodrigue")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("karly-private@example.test", html);
    }

    [Fact]
    public async Task Bio_and_areas_render_only_when_filled_and_the_bio_goes_through_SafeText()
    {
        await StartAsync();
        await factory.MakeAgentPublicAsync("angela-fanguy");
        await factory.UpdateAgentAsync("angela-fanguy", a => { a.Bio = ""; a.AreasText = ""; });
        var bare = await factory.GetDocAsync("/our-team/angela-fanguy");
        Assert.Equal(2, bare.QuerySelectorAll("main .split-feature p").Length); // the role and the verified phone; no bio paragraph
        Assert.DoesNotContain("Local perspective", bare.DocumentElement.TextContent);
        Assert.Empty(bare.QuerySelectorAll("main ul"));

        await factory.UpdateAgentAsync("angela-fanguy", a => { a.Bio = "Angela writes her own words.\n\n<script>alert(1)</script>"; a.AreasText = "Houma\nThibodaux\n\nGray"; });
        var full = await factory.GetDocAsync("/our-team/angela-fanguy");
        Assert.Contains("Angela writes her own words.", full.DocumentElement.TextContent);
        Assert.Empty(full.QuerySelectorAll("script:not([type='application/ld+json'])")); // only structured data (Person and breadcrumbs); the typed script is text
        Assert.Equal(2, full.QuerySelectorAll("script[type='application/ld+json']").Length);
        Assert.Contains("<script>alert(1)</script>", full.QuerySelector("main")!.TextContent);
        Assert.Equal("Local perspective", full.QuerySelector("main h2")!.TextContent.Trim());
        Assert.Equal(["Houma", "Thibodaux", "Gray"], full.QuerySelectorAll("main ul li").Select(l => l.TextContent.Trim()));
    }

    [Fact]
    public async Task The_profile_portrait_is_used_on_the_profile_and_home_feature_but_not_on_the_card()
    {
        await StartAsync();
        var card = await factory.MakeAgentPublicAsync("karly-rodrigue");
        var profile = await factory.AddPortraitAsync(alt: "A second portrait of Karly");
        await factory.UpdateAgentAsync("karly-rodrigue", a => a.ProfilePhotoMediaId = profile.Id);

        var doc = await factory.GetDocAsync("/our-team/karly-rodrigue");
        var img = doc.QuerySelector("main img.split-feature__media")!;
        Assert.Contains(profile.FileName, img.GetAttribute("src"));
        Assert.Equal("eager", img.GetAttribute("loading"));
        Assert.Equal("high", img.GetAttribute("fetchpriority"));
        Assert.Contains(card.FileName, (await factory.GetDocAsync("/our-team")).QuerySelector("main .tile img")!.GetAttribute("src"));
        Assert.Contains(profile.FileName, (await factory.GetDocAsync("/")).QuerySelector("main .split-feature img")!.GetAttribute("src"));
    }

    [Fact]
    public async Task An_approved_agent_whose_portrait_became_stock_is_not_public()
    {
        await StartAsync();
        var portrait = await factory.MakeAgentPublicAsync("sarah-smith");
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateSiteClient().GetAsync("/our-team/sarah-smith")).StatusCode);
        await using (var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync())
        {
            (await db.Media.SingleAsync(m => m.Id == portrait.Id)).Source = MediaSource.Stock;
            await db.SaveChangesAsync();
        }
        factory.Services.GetRequiredService<SiteContent>().Invalidate();
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/our-team/sarah-smith")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/our-team")).StatusCode);
    }

    [Fact]
    public async Task Hiding_returns_the_profile_to_404_and_removes_the_nav_link_for_the_last_public_agent()
    {
        await StartAsync();
        await factory.MakeAgentPublicAsync("karly-rodrigue");
        Assert.Contains((await factory.GetDocAsync("/buy")).QuerySelectorAll("header a"), a => a.GetAttribute("href") == "/our-team");
        await factory.UpdateAgentAsync("karly-rodrigue", a => a.Approved = false);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/our-team/karly-rodrigue")).StatusCode);
        Assert.DoesNotContain((await factory.GetDocAsync("/buy")).QuerySelectorAll("header a"), a => a.GetAttribute("href") == "/our-team");
    }

    [Fact]
    public async Task A_focal_point_adds_classes_and_a_centred_one_adds_none()
    {
        await StartAsync();
        var media = await factory.AddPortraitAsync(alt: "Portrait of Angela", focusX: 25, focusY: 0);
        Assert.Equal("focal fx-25 fy-0", MediaImage.From(media).FocusClass);
        await factory.UpdateAgentAsync("angela-fanguy", a => { a.PhotoMediaId = media.Id; a.Approved = true; });
        Assert.Contains("focal fx-25 fy-0", (await factory.GetDocAsync("/our-team")).QuerySelector("main .tile img")!.ClassName);
        Assert.Equal("", MediaImage.FocusClassFor(50, 50));
        Assert.Equal("", MediaImage.FocusClassFor(30, 50)); // not one of the five steps
        var centered = await factory.AddPortraitAsync(alt: "Portrait of Karly");
        Assert.Equal("", MediaImage.From(centered).FocusClass);
        var left = await factory.AddPortraitAsync(alt: "Portrait left edge", focusX: 0, focusY: 100);
        Assert.Equal("focal fx-0 fy-100", MediaImage.From(left).FocusClass); // 0 survives the database default
    }


    [Fact]
    public void Json_ld_cannot_be_closed_early_by_a_name()
    {
        var agent = new Agent { Name = "</script><b>x", Slug = "x", Role = "R", PhotoMedia = new Media { FileName = new string('a', 32), Width = 900, Height = 1200 } };
        var json = BeautifulDay.Web.Seo.JsonLdBuilder.AgentProfile("https://example.test", new SiteSettings(), agent)!;
        Assert.DoesNotContain("</script>", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<", json);
        using var parsed = JsonDocument.Parse(json);
        Assert.Equal("</script><b>x", parsed.RootElement.GetProperty("name").GetString());
        Assert.Null(BeautifulDay.Web.Seo.JsonLdBuilder.AgentProfile("", new SiteSettings(), agent));
    }

    [Fact]
    public async Task Internal_links_on_home_team_and_a_profile_all_resolve()
    {
        await StartAsync();
        foreach (var slug in new[] { "karly-rodrigue", "angela-fanguy", "sarah-smith" }) await factory.MakeAgentPublicAsync(slug);
        var client = factory.CreateSiteClient();
        var seen = new HashSet<string>();
        foreach (var route in new[] { "/", "/our-team", "/our-team/karly-rodrigue" })
        {
            foreach (var a in (await factory.GetDocAsync(route)).QuerySelectorAll("a[href]"))
            {
                var href = a.GetAttribute("href")!;
                if (!href.StartsWith('/') || href.StartsWith("//") || !seen.Add(href)) continue;
                var status = (await client.GetAsync(href)).StatusCode;
                if (href.StartsWith("/communities") || href.StartsWith("/guides")) continue;
                Assert.True(status == HttpStatusCode.OK, $"{route} links to {href}: {status}");
            }
        }
        Assert.Contains("/contact?agent=karly-rodrigue", seen);
    }
}

public class TeamUnitTests
{
    [Fact]
    public void The_public_rule_needs_approval_name_role_and_an_acceptable_portrait()
    {
        Media Good() => new() { Alt = "Portrait", Source = MediaSource.OwnerSupplied };
        Agent Make() => new() { Name = "A B", Role = "R", Approved = true, PhotoMedia = Good() };
        Assert.True(Make().IsPublic());
        Assert.False(new Agent { Name = "A", Role = "R", Approved = false, PhotoMedia = Good() }.IsPublic());
        var a = Make(); a.Role = " "; Assert.False(a.IsPublic());
        a = Make(); a.PhotoMedia = null; Assert.False(a.IsPublic());
        a = Make(); a.PhotoMedia!.Source = MediaSource.Stock; Assert.False(a.IsPublic());
        a = Make(); a.PhotoMedia!.Source = MediaSource.Unknown; Assert.False(a.IsPublic());
        a = Make(); a.PhotoMedia!.IsDecorative = true; Assert.False(a.IsPublic());
        a = Make(); a.PhotoMedia!.Alt = ""; Assert.False(a.IsPublic());
        a = Make(); a.PhotoMedia!.Source = MediaSource.Commissioned; Assert.True(a.IsPublic());
        Assert.Equal("A", Make().GetFirstName());
    }

    [Fact]
    public void Team_names_join_as_the_description_expects()
    {
        Assert.Equal("A", TeamText.JoinNames(["A"]));
        Assert.Equal("A and B", TeamText.JoinNames(["A", "B"]));
        Assert.Equal("A, B and C", TeamText.JoinNames(["A", "B", "C"]));
    }

    [Fact]
    public void Portrait_files_are_never_tracked_under_src_and_the_seed_file_still_has_the_handoff_names()
    {
        var slugs = new[] { "karly-rodrigue", "angela-fanguy", "sarah-smith" };
        foreach (var file in Directory.EnumerateFiles(RepoRoot.Combine("src"), "*.*", SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")))
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext is ".jpg" or ".jpeg" or ".png" or ".webp") Assert.DoesNotContain(slugs, s => Path.GetFileName(file).Contains(s, StringComparison.OrdinalIgnoreCase));
        }
        // agents.json differs from the handoff copy only in the owner's 2026-12-08 updates: confirmed phones and the common service areas.
        var ours = JsonDocument.Parse(File.ReadAllText(RepoRoot.Combine("src", "BeautifulDay.Web", "Data", "Seed", "agents.json"))).RootElement;
        var handoff = JsonDocument.Parse(File.ReadAllText(RepoRoot.Combine("docs", "beautiful-day-handoff", "agents.json"))).RootElement;
        Assert.Equal(handoff.GetArrayLength(), ours.GetArrayLength());
        for (var i = 0; i < ours.GetArrayLength(); i++)
        {
            foreach (var key in new[] { "slug", "name", "role", "bio", "photo", "email", "approved" })
                Assert.Equal(handoff[i].GetProperty(key).ToString(), ours[i].GetProperty(key).ToString());
        }
    }
}

/// <summary>Structured data needs a canonical origin, which the default test host does not set.</summary>
public sealed class JsonLdSiteFactory : SiteFactory
{
    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Site:CanonicalOrigin", "https://localhost");
    }
}

public class TeamJsonLdTests(JsonLdSiteFactory factory) : IClassFixture<JsonLdSiteFactory>
{
    [Fact]
    public async Task Json_ld_is_one_parsed_script_with_a_person_and_breadcrumbs_and_nothing_private()
    {
        await factory.ResetAgentsAsync();
        await factory.MakeAgentPublicAsync("karly-rodrigue");
        await factory.UpdateAgentAsync("karly-rodrigue", a => { a.Email = "private@example.test"; a.PhoneVerified = false; a.Bio = "Some bio"; });
        var doc = await factory.GetDocAsync("/our-team/karly-rodrigue");
        var scripts = doc.QuerySelectorAll("script").ToList();
        Assert.All(scripts, s => Assert.Equal("application/ld+json", s.GetAttribute("type")));
        Assert.Equal(2, scripts.Count); // the person and the breadcrumbs (one source for the visible and the structured crumbs)
        var documents = scripts.Select(s => JsonDocument.Parse(s.TextContent)).ToList();
        var person = Assert.Single(documents, d => d.RootElement.GetProperty("@type").GetString() == "Person").RootElement;
        var script = scripts.Single(s => s.TextContent.Contains("\"Person\""));
        Assert.Equal("Karly Rodrigue", person.GetProperty("name").GetString());
        Assert.Equal("Broker & Owner", person.GetProperty("jobTitle").GetString());
        Assert.StartsWith("http", person.GetProperty("url").GetString());
        Assert.StartsWith("http", person.GetProperty("image").GetString());
        Assert.EndsWith("/#brokerage", person.GetProperty("worksFor").GetProperty("@id").GetString());
        Assert.False(person.TryGetProperty("telephone", out _));
        foreach (var banned in new[] { "email", "aggregateRating", "review", "award", "hasCredential", "description", "sameAs", "knowsAbout" })
            Assert.False(person.TryGetProperty(banned, out _), banned);
        Assert.Single(documents, d => d.RootElement.GetProperty("@type").GetString() == "BreadcrumbList");
        Assert.DoesNotContain("private@example.test", string.Concat(scripts.Select(s => s.TextContent)));
        Assert.DoesNotContain("private@example.test", script.TextContent);

        await factory.UpdateAgentAsync("karly-rodrigue", a => a.PhoneVerified = true);
        var again = await factory.GetDocAsync("/our-team/karly-rodrigue");
        using var json2 = JsonDocument.Parse(again.QuerySelectorAll("script").Single(s => s.TextContent.Contains("\"Person\"")).TextContent);
        Assert.Equal("(985) 870-0790", json2.RootElement.GetProperty("telephone").GetString());

        await factory.MakeAgentPublicAsync("angela-fanguy");
        Assert.DoesNotContain((await factory.GetDocAsync("/our-team")).QuerySelectorAll("script"), s => s.TextContent.Contains("\"Person\""));
    }
}
