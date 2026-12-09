using System.IO.Compression;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using BeautifulDay.Web.Seo;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

/// <summary>Data set-up shared by the S10 fixtures, for any host (development or production) through its service provider.</summary>
internal static class S10Data
{
    public static async Task MakeAgentPublicAsync(IServiceProvider services, string slug)
    {
        var library = services.GetRequiredService<MediaLibrary>();
        var (media, error) = await library.AddAsync(TestImages.Make(900, 1200), "Portrait of " + slug, false, new MediaProvenance(MediaSource.OwnerSupplied), focusX: 50, focusY: 50);
        if (media is null) throw new InvalidOperationException(error);
        await using (var db = await services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync())
        {
            var agent = await db.Agents.SingleAsync(a => a.Slug == slug);
            agent.PhotoMediaId = media.Id;
            agent.Approved = true;
            await db.SaveChangesAsync();
        }
        services.GetRequiredService<SiteContent>().Invalidate();
    }

    public static async Task<string> TitleOfAsync(IServiceProvider services, string pageKey) =>
        (await services.GetRequiredService<SiteContent>().GetAsync()).Page(pageKey)!.Title;
}

public class PageMetaTests
{
    [Theory]
    [InlineData("https://www.example.com", "/", "https://www.example.com/")]
    [InlineData("https://www.example.com", "", "https://www.example.com/")]
    [InlineData("https://www.example.com/", "/Buy", "https://www.example.com/buy")]
    [InlineData("https://www.example.com", "/buy/", "https://www.example.com/buy")]
    [InlineData("https://www.example.com", "/contact?agent=x#f", "https://www.example.com/contact")]
    [InlineData("https://www.example.com", "/Communities/Houma/", "https://www.example.com/communities/houma")]
    [InlineData("https://www.example.com", "/our-team/Karly-Rodrigue#top", "https://www.example.com/our-team/karly-rodrigue")]
    [InlineData("", "/buy", null)]
    [InlineData("   ", "/buy", null)]
    [InlineData(null, "/buy", null)]
    public void Canonical_url_is_the_origin_plus_the_lower_case_path_without_query_fragment_or_trailing_slash(string? origin, string path, string? expected) =>
        Assert.Equal(expected, PageMeta.CanonicalUrl(origin, path));

    [Fact]
    public void The_open_graph_image_is_the_derivative_nearest_1200_and_carries_alt_only_for_a_described_photograph()
    {
        var media = new Media { FileName = new string('a', 32), Width = 2000, Height = 1000, Alt = "A porch", Source = MediaSource.OwnerSupplied };
        var info = PageMeta.FromMedia("https://www.example.com", media)!;
        Assert.Equal($"https://www.example.com/media/{media.FileName}-1200.webp", info.Url);
        Assert.Equal((1200, 600, "A porch"), (info.Width, info.Height, info.Alt));
        media.IsDecorative = true;
        Assert.Null(PageMeta.FromMedia("https://www.example.com", media)!.Alt);
        media.IsDecorative = false;
        media.Alt = " ";
        Assert.Null(PageMeta.FromMedia("https://www.example.com", media)!.Alt);
        var small = new Media { FileName = new string('b', 32), Width = 700, Height = 700 };
        Assert.EndsWith("-700.webp", PageMeta.FromMedia("https://www.example.com", small)!.Url);
        Assert.Null(PageMeta.FromMedia("https://www.example.com", null));
    }

    [Fact]
    public void Without_a_photograph_the_open_graph_image_is_the_logo_and_an_unknown_source_is_never_used()
    {
        var hero = new Media { FileName = new string('c', 32), Width = 2000, Height = 1000, Alt = "x", Source = MediaSource.Unknown };
        var page = new SitePage { Key = "home", HeroMedia = hero };
        var snapshot = new SiteSnapshot(new SiteSettings(), new Dictionary<string, SitePage> { ["home"] = page }, new Dictionary<string, string>(), [], []);
        var logo = PageMeta.Image("https://www.example.com", null, snapshot);
        Assert.Equal("https://www.example.com/images/BeautifulDayRealty_logo.webp", logo.Url);
        Assert.Equal((2000, 990, "Beautiful Day Realty, LLC"), (logo.Width, logo.Height, logo.Alt));
        hero.Source = MediaSource.OwnerSupplied;
        Assert.Contains("/media/", PageMeta.Image("https://www.example.com", null, snapshot).Url);
    }
}

public class JsonLdBuilderTests
{
    private const string Origin = "https://www.example.com";

    private static SiteSettings Seeded() => new()
    {
        LegalName = "Beautiful Day Realty, LLC", Street = "210 Edith St", City = "Houma", State = "LA", Postal = "70360",
        AreasServedText = "Terrebonne Parish\nLafourche Parish",
    };

    private static JsonObject Parse(string? json) => JsonNode.Parse(json!)!.AsObject();

    [Fact]
    public void The_brokerage_node_equals_the_schema_template_after_the_origin_is_substituted()
    {
        var template = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "brokerage.schema.template.json")).Replace("{{canonicalOrigin}}", Origin);
        var built = JsonLdBuilder.Brokerage(Origin + "/", Seeded());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(template), JsonNode.Parse(built!)), built);
        Assert.Equal(["@context", "@type", "@id", "name", "url", "logo", "address", "areaServed"], Parse(built).Select(p => p.Key));
    }

    [Fact]
    public void Telephone_appears_only_when_verified_and_email_and_same_as_only_when_filled()
    {
        var settings = Seeded();
        settings.Phone = "(985) 555-0100";
        var bare = Parse(JsonLdBuilder.Brokerage(Origin, settings));
        foreach (var name in new[] { "telephone", "email", "sameAs" }) Assert.False(bare.ContainsKey(name), name);

        settings.PhoneVerified = true;
        settings.Email = "hello@example.com";
        settings.FacebookUrl = "https://www.facebook.com/example";
        settings.GoogleBusinessProfileUrl = "https://g.page/example";
        var full = Parse(JsonLdBuilder.Brokerage(Origin, settings));
        Assert.Equal("(985) 555-0100", (string?)full["telephone"]);
        Assert.Equal("hello@example.com", (string?)full["email"]);
        Assert.Equal(["https://www.facebook.com/example", "https://g.page/example"], full["sameAs"]!.AsArray().Select(n => (string?)n));
        Assert.Equal(["telephone", "email", "sameAs"], full.Select(p => p.Key).Skip(8));
    }

    [Theory]
    [InlineData("Street")]
    [InlineData("City")]
    [InlineData("State")]
    [InlineData("Postal")]
    public void The_address_is_left_out_entirely_when_any_part_is_blank_and_so_are_the_areas_when_none(string blank)
    {
        var settings = Seeded();
        typeof(SiteSettings).GetProperty(blank)!.SetValue(settings, "");
        settings.AreasServedText = " \n ";
        var node = Parse(JsonLdBuilder.Brokerage(Origin, settings));
        Assert.False(node.ContainsKey("address"));
        Assert.False(node.ContainsKey("areaServed"));
        Assert.Equal("RealEstateAgent", (string?)node["@type"]);
    }

    [Fact]
    public void Nothing_is_emitted_without_an_origin()
    {
        Assert.Null(JsonLdBuilder.Brokerage(null, Seeded()));
        Assert.Null(JsonLdBuilder.Brokerage("  ", Seeded()));
        Assert.Null(JsonLdBuilder.Breadcrumbs("", [("Buy", null)], null));
        Assert.Null(JsonLdBuilder.GuideArticle(null, Seeded(), Guide()));
        Assert.Null(JsonLdBuilder.AgentProfile(null, Seeded(), new Agent { Name = "A", Slug = "a" }));
    }

    [Fact]
    public void Breadcrumbs_start_at_home_number_from_one_and_end_at_the_page_url()
    {
        var node = Parse(JsonLdBuilder.Breadcrumbs(Origin, [("Communities", "/communities"), ("Houma", null)], Origin + "/communities/houma"));
        Assert.Equal("BreadcrumbList", (string?)node["@type"]);
        var items = node["itemListElement"]!.AsArray().Select(n => n!.AsObject()).ToList();
        Assert.Equal([1, 2, 3], items.Select(i => (int)i["position"]!));
        Assert.Equal(["Home", "Communities", "Houma"], items.Select(i => (string?)i["name"]));
        Assert.Equal([Origin + "/", Origin + "/communities", Origin + "/communities/houma"], items.Select(i => (string?)i["item"]));
        Assert.All(items, i => Assert.Equal("ListItem", (string?)i["@type"]));
    }

    private static Guide Guide(bool image = false) => new("jobs", "Jobs in the region", "A short summary.", "Body", "Beautiful Day Realty", new DateOnly(2026, 12, 8),
        [new GuideSource("A source", "https://example.org/")], new SitePage { Key = "guide-jobs", Published = true, HeroMedia = image ? new Media { FileName = new string('d', 32), Width = 1600, Height = 900, Alt = "Marsh", Source = MediaSource.OwnerSupplied } : null });

    [Fact]
    public void The_article_has_the_reviewed_date_as_modified_the_brokerage_as_author_and_no_published_date_or_invented_image()
    {
        var node = Parse(JsonLdBuilder.GuideArticle(Origin, Seeded(), Guide()));
        Assert.Equal("Article", (string?)node["@type"]);
        Assert.Equal(Origin + "/guides/jobs#article", (string?)node["@id"]);
        Assert.Equal("Jobs in the region", (string?)node["headline"]);
        Assert.Equal("A short summary.", (string?)node["description"]);
        Assert.Equal(Origin + "/guides/jobs", (string?)node["mainEntityOfPage"]);
        Assert.Equal("2026-12-08", (string?)node["dateModified"]);
        Assert.False(node.ContainsKey("datePublished"));
        Assert.False(node.ContainsKey("image"));
        foreach (var role in new[] { "author", "publisher" })
        {
            Assert.Equal(Origin + "/#brokerage", (string?)node[role]!["@id"]);
            Assert.Equal("Organization", (string?)node[role]!["@type"]);
            Assert.Equal("Beautiful Day Realty, LLC", (string?)node[role]!["name"]);
        }
        Assert.StartsWith(Origin + "/media/", (string?)Parse(JsonLdBuilder.GuideArticle(Origin, Seeded(), Guide(image: true)))["image"]);
        Assert.False(Parse(JsonLdBuilder.GuideArticle(Origin, Seeded(), Guide() with { Summary = " " })).ContainsKey("description"));
    }

    [Fact]
    public void Every_builder_output_is_free_of_empty_values_placeholders_ratings_reviews_and_faq()
    {
        var agent = new Agent { Name = "Karly", Slug = "karly", Role = "Broker", PhotoMedia = new Media { FileName = new string('e', 32), Width = 900, Height = 1200 } };
        var documents = new[]
        {
            JsonLdBuilder.Brokerage(Origin, Seeded()), JsonLdBuilder.Brokerage(Origin, new SiteSettings()),
            JsonLdBuilder.Breadcrumbs(Origin, [("Buy", null)], Origin + "/buy"),
            JsonLdBuilder.GuideArticle(Origin, new SiteSettings(), Guide()), JsonLdBuilder.AgentProfile(Origin, new SiteSettings(), agent),
        };
        foreach (var json in documents)
        {
            Assert.NotNull(json);
            AssertClean(json!);
        }
    }

    /// <summary>No empty string, null, placeholder, rating, review or FAQ anywhere in the document.</summary>
    internal static void AssertClean(string json)
    {
        Assert.DoesNotContain("\"\"", json);
        Assert.DoesNotContain("null", json);
        foreach (var banned in new[] { "REPLACE", "aggregateRating", "\"review\"", "FAQPage", "openingHours", "geo" }) Assert.DoesNotContain(banned, json);
    }
}

/// <summary>Head tags and structured data on the development host (canonical origin <c>https://localhost:7101</c>).</summary>
public class HeadAndStructuredDataTests(SiteFactory factory) : IClassFixture<SiteFactory>, IAsyncLifetime
{
    private const string Origin = "https://localhost:7101";

    public async Task InitializeAsync()
    {
        await factory.ResetAgentsAsync();
        await factory.MakeAgentPublicAsync("karly-rodrigue");
        await GuideTestHelpers.SetAsync(factory, "jobs", true);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static List<JsonObject> LdDocuments(AngleSharp.Dom.IDocument doc) =>
        doc.QuerySelectorAll("script[type='application/ld+json']").Select(s => JsonNode.Parse(s.TextContent)!.AsObject()).ToList();

    private static string Type(JsonObject node) => (string)node["@type"]!;

    private static string Meta(AngleSharp.Dom.IDocument doc, string selector) => doc.QuerySelector(selector)?.GetAttribute("content") ?? "";

    [Theory]
    [InlineData("/", "/", "website")]
    [InlineData("/buy", "/buy", "website")]
    [InlineData("/Buy", "/buy", "website")]
    [InlineData("/buy/", "/buy", "website")]
    [InlineData("/contact?agent=x", "/contact", "website")]
    [InlineData("/our-team/karly-rodrigue", "/our-team/karly-rodrigue", "profile")]
    [InlineData("/communities/houma", "/communities/houma", "website")]
    [InlineData("/guides/jobs", "/guides/jobs", "article")]
    public async Task Indexable_pages_have_one_lower_case_canonical_and_open_graph_tags_with_absolute_https_urls(string request, string canonicalPath, string ogType)
    {
        var doc = await factory.GetDocAsync(request);
        var canonical = Assert.Single(doc.QuerySelectorAll("link[rel=canonical]")).GetAttribute("href")!;
        Assert.Equal(Origin + canonicalPath.TrimEnd('/') + (canonicalPath == "/" ? "/" : ""), canonical);
        Assert.Equal(canonical, canonical.ToLowerInvariant());
        Assert.Equal(canonical, Meta(doc, "meta[property='og:url']"));
        Assert.Equal(ogType, Meta(doc, "meta[property='og:type']"));
        Assert.Equal("Beautiful Day Realty", Meta(doc, "meta[property='og:site_name']"));
        Assert.Equal(doc.Title, Meta(doc, "meta[property='og:title']"));
        Assert.Equal(Meta(doc, "meta[name=description]"), Meta(doc, "meta[property='og:description']"));
        Assert.Equal("summary_large_image", Meta(doc, "meta[name='twitter:card']"));
        Assert.Equal("#000000", Meta(doc, "meta[name=theme-color]"));
        var image = Meta(doc, "meta[property='og:image']");
        Assert.True(Uri.TryCreate(image, UriKind.Absolute, out var imageUri) && imageUri.Scheme == Uri.UriSchemeHttps, image);
        Assert.True(int.Parse(Meta(doc, "meta[property='og:image:width']")) > 0);
        Assert.True(int.Parse(Meta(doc, "meta[property='og:image:height']")) > 0);
        foreach (var multiple in new[] { "og:url", "og:type", "og:title", "og:image" }) Assert.Single(doc.QuerySelectorAll($"meta[property='{multiple}']"));
    }

    [Fact]
    public async Task The_agent_profile_preview_is_her_card_portrait_and_a_logo_page_carries_the_logo_with_its_alt_text()
    {
        var profile = await factory.GetDocAsync("/our-team/karly-rodrigue");
        Assert.Contains("/media/", Meta(profile, "meta[property='og:image']"));
        Assert.Equal("Portrait of karly-rodrigue", Meta(profile, "meta[property='og:image:alt']"));

        var privacy = await factory.GetDocAsync("/privacy");
        var home = await factory.GetDocAsync("/");
        // The seeded home hero has no uploaded photograph here, so the logo stands in.
        if (!Meta(home, "meta[property='og:image']").Contains("/media/"))
        {
            Assert.Equal(Origin + "/images/BeautifulDayRealty_logo.webp", Meta(privacy, "meta[property='og:image']"));
            Assert.Equal("2000", Meta(privacy, "meta[property='og:image:width']"));
            Assert.Equal("990", Meta(privacy, "meta[property='og:image:height']"));
            Assert.Equal("Beautiful Day Realty, LLC", Meta(privacy, "meta[property='og:image:alt']"));
        }
    }

    [Theory]
    [InlineData("/thanks/contact")]
    [InlineData("/does-not-exist")]
    [InlineData("/Error")]
    public async Task Pages_that_must_not_be_indexed_have_neither_a_canonical_nor_open_graph_tags(string path)
    {
        var doc = await factory.GetDocAsync(path);
        Assert.Empty(doc.QuerySelectorAll("link[rel=canonical]"));
        Assert.Empty(doc.QuerySelectorAll("meta[property^='og:']"));
        Assert.Empty(doc.QuerySelectorAll("meta[name='twitter:card']"));
        Assert.DoesNotContain(doc.QuerySelectorAll("script[type='application/ld+json']"), s => s.TextContent.Contains("Article"));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/contact")]
    public async Task Home_and_contact_carry_the_brokerage_node_equal_to_the_template(string path)
    {
        var doc = await factory.GetDocAsync(path);
        var node = Assert.Single(LdDocuments(doc), n => Type(n) == "RealEstateAgent");
        var template = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "brokerage.schema.template.json")).Replace("{{canonicalOrigin}}", Origin);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(template), node), node.ToJsonString());
    }

    [Fact]
    public async Task Every_page_with_breadcrumbs_has_exactly_one_breadcrumb_list_that_matches_the_visible_crumbs()
    {
        await factory.MakeAgentPublicAsync("angela-fanguy");
        var paths = new[]
        {
            "/buy", "/sell", "/relocate", "/rentals", "/contact", "/home-valuation", "/showing", "/relocation-guide", "/privacy", "/accessibility",
            "/our-team", "/our-team/karly-rodrigue", "/communities", "/communities/houma", "/guides", "/guides/jobs",
        };
        foreach (var path in paths)
        {
            var doc = await factory.GetDocAsync(path);
            var crumbs = doc.QuerySelectorAll("nav.breadcrumbs li").Select(li => li.TextContent.Trim()).ToList();
            var list = Assert.Single(LdDocuments(doc), n => Type(n) == "BreadcrumbList");
            var items = list["itemListElement"]!.AsArray().Select(n => n!.AsObject()).ToList();
            Assert.Equal(crumbs, items.Select(i => (string)i["name"]!));
            Assert.Equal(Enumerable.Range(1, crumbs.Count), items.Select(i => (int)i["position"]!));
            Assert.Equal(Meta(doc, "link[rel=canonical]") is { Length: > 0 } c ? c : doc.QuerySelector("link[rel=canonical]")!.GetAttribute("href"), (string)items[^1]["item"]!);
            Assert.Equal(Origin + "/", (string)items[0]["item"]!);
        }
        var home = await factory.GetDocAsync("/");
        Assert.DoesNotContain(LdDocuments(home), n => Type(n) == "BreadcrumbList");
    }

    [Fact]
    public async Task A_profile_has_one_person_a_guide_has_one_article_and_no_document_holds_an_empty_value()
    {
        var profile = LdDocuments(await factory.GetDocAsync("/our-team/karly-rodrigue"));
        Assert.Single(profile, n => Type(n) == "Person");
        Assert.Single(profile, n => Type(n) == "BreadcrumbList");
        var guide = LdDocuments(await factory.GetDocAsync("/guides/jobs"));
        Assert.Single(guide, n => Type(n) == "Article");
        foreach (var path in new[] { "/", "/contact", "/buy", "/communities/houma", "/guides/jobs", "/our-team/karly-rodrigue" })
        {
            foreach (var script in (await factory.GetDocAsync(path)).QuerySelectorAll("script[type='application/ld+json']"))
            {
                JsonLdBuilderTests.AssertClean(script.TextContent);
            }
        }
    }

}

/// <summary>A Production host with <c>Site:LaunchApproved</c> true, three public agents' worth of data set up below, and the sitemap tests.</summary>
public sealed class SitemapFactory : ProductionSiteFactory
{
    public SitemapFactory() { Settings["Site:LaunchApproved"] = "true"; }
}

public class SitemapTests(SitemapFactory factory) : IClassFixture<SitemapFactory>, IAsyncLifetime
{
    private static readonly XNamespace Ns = "http://www.sitemaps.org/schemas/sitemap/0.9";

    public async Task InitializeAsync()
    {
        _ = factory.Client(); // starts the host
        foreach (var slug in new[] { "karly-rodrigue", "angela-fanguy" }) await S10Data.MakeAgentPublicAsync(factory.Services, slug);
        foreach (var slug in new[] { "flood-zones-insurance", "jobs" }) await GuideTestHelpers.SetAsync(factory, slug, true);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<IReadOnlyList<SitemapEntry>> BuildAsync() =>
        await SiteMap.BuildAsync("https://www.beautifuldayrealty.com", factory.Services.GetRequiredService<SiteContent>(), factory.Services.GetRequiredService<ILiveRoutes>());

    private static string Normalize(string href)
    {
        var path = href.Split('?', '#')[0].ToLowerInvariant();
        return path.Length > 1 ? path.TrimEnd('/') : "/";
    }

    [Fact]
    public async Task The_sitemap_lists_exactly_the_built_routes_each_with_a_canonical_loc_and_a_date()
    {
        var response = await factory.GetAsync(Http.Www + "/sitemap.xml");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/xml; charset=utf-8", response.Header("Content-Type"));
        Assert.Equal("public, max-age=3600", response.Header("Cache-Control"));
        var xml = XDocument.Parse(await response.BodyAsync());
        Assert.Equal(Ns + "urlset", xml.Root!.Name);
        var urls = xml.Root.Elements(Ns + "url").ToList();
        var built = await BuildAsync();
        Assert.Equal(built.Select(e => e.Url), urls.Select(u => u.Element(Ns + "loc")!.Value));
        foreach (var url in urls)
        {
            var loc = url.Element(Ns + "loc")!.Value;
            Assert.StartsWith("https://www.beautifuldayrealty.com/", loc);
            Assert.Equal(loc, PageMeta.CanonicalUrl("https://www.beautifuldayrealty.com", new Uri(loc).AbsolutePath));
            Assert.Matches(@"^\d{4}-\d{2}-\d{2}$", url.Element(Ns + "lastmod")!.Value);
        }
        var text = string.Join("\n", urls.Select(u => u.Element(Ns + "loc")!.Value));
        foreach (var hidden in new[] { "sarah-smith", "west-end", "/guides/schools", "/guides/culture-food", "/thanks", "/not-found", "/error", "/admin", "/account", "/internal", "/media", "/healthz" })
            Assert.DoesNotContain(hidden, text);
        foreach (var shown in new[] { "/our-team/karly-rodrigue", "/our-team/angela-fanguy", "/communities/houma", "/communities/bayou-cane", "/communities/thibodaux", "/guides/jobs", "/guides/flood-zones-insurance" })
            Assert.Contains("https://www.beautifuldayrealty.com" + shown, text);
    }

    [Fact]
    public async Task The_routes_are_the_set_reached_by_following_internal_links_from_home_except_thank_you_pages()
    {
        var seen = new HashSet<string> { "/" };
        var queue = new Queue<string>(["/"]);
        while (queue.Count > 0)
        {
            var path = queue.Dequeue();
            var response = await factory.GetAsync(Http.Www + path);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{path} answered {(int)response.StatusCode}");
            foreach (var a in (await response.DocAsync()).QuerySelectorAll("a[href]"))
            {
                var href = a.GetAttribute("href")!;
                if (!href.StartsWith('/') || href.StartsWith("//")) continue;
                var next = Normalize(href);
                if (next.StartsWith("/thanks/") || next.StartsWith("/media/") || Regex.IsMatch(next, @"\.\w{2,5}$")) continue;
                if (seen.Add(next)) queue.Enqueue(next);
            }
        }
        var built = (await BuildAsync()).Select(e => e.Path).ToHashSet();
        Assert.Equal(built.OrderBy(p => p, StringComparer.Ordinal), seen.OrderBy(p => p, StringComparer.Ordinal));
    }

    [Fact]
    public async Task Robots_lists_the_sitemap_and_the_other_hosts_have_none()
    {
        var lines = (await (await factory.GetAsync(Http.Www + "/robots.txt")).BodyAsync()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains("Sitemap: https://www.beautifuldayrealty.com/sitemap.xml", lines);
        foreach (var prefix in new[] { "/thanks/", "/admin", "/account", "/internal" }) Assert.Contains("Disallow: " + prefix, lines);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.GetAsync(Http.Admin + "/sitemap.xml")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.GetAsync(Http.Siteasp + "/sitemap.xml")).StatusCode);
        Assert.DoesNotContain("Sitemap:", await (await factory.GetAsync(Http.Admin + "/robots.txt")).BodyAsync());
    }

    [Fact]
    public async Task Every_listed_page_has_a_unique_title_a_description_one_stylesheet_and_names_nothing_hidden()
    {
        var titles = new Dictionary<string, string>();
        var snapshot = await factory.Services.GetRequiredService<SiteContent>().GetAsync();
        var hiddenNames = new List<string> { "Sarah", "West End" };
        hiddenNames.AddRange(snapshot.Guides.Where(g => !g.IsPublic).Select(g => g.Title).OfType<string>());
        foreach (var entry in await BuildAsync())
        {
            var doc = await (await factory.GetAsync(Http.Www + entry.Path)).DocAsync();
            var title = doc.Title!.Trim();
            Assert.NotEmpty(title);
            Assert.True(titles.TryAdd(title, entry.Path), $"{entry.Path} repeats the title of {titles.GetValueOrDefault(title)}: {title}");
            var description = doc.QuerySelector("meta[name=description]")?.GetAttribute("content") ?? "";
            Assert.False(string.IsNullOrWhiteSpace(description), $"{entry.Path} has no meta description");
            Assert.Single(doc.QuerySelectorAll("link[rel=stylesheet]"));
            foreach (var hidden in hiddenNames)
            {
                Assert.DoesNotContain(hidden, title + " " + description, StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}

public class UnlaunchedSitemapTests(UnlaunchedSiteFactory factory) : IClassFixture<UnlaunchedSiteFactory>
{
    [Fact]
    public async Task While_the_site_is_not_launched_there_is_no_sitemap_and_robots_disallows_everything()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await factory.GetAsync(Http.Www + "/sitemap.xml")).StatusCode);
        Assert.Equal("User-agent: *\nDisallow: /\n", await (await factory.GetAsync(Http.Www + "/robots.txt")).BodyAsync());
    }
}

public class SecurityHeaderTests(ProductionSiteFactory factory) : IClassFixture<ProductionSiteFactory>
{
    public const string ExpectedCsp = "default-src 'self'; script-src 'none'; style-src 'self'; img-src 'self' data:; font-src 'self'; connect-src 'self'; form-action 'self'; base-uri 'self'; frame-ancestors 'none'; object-src 'none'";

    private static void AssertSecurityHeaders(HttpResponseMessage response, string what)
    {
        Assert.True(ExpectedCsp == response.Header("Content-Security-Policy"), $"{what}: CSP");
        Assert.True("nosniff" == response.Header("X-Content-Type-Options"), $"{what}: X-Content-Type-Options");
        Assert.True("strict-origin-when-cross-origin" == response.Header("Referrer-Policy"), $"{what}: Referrer-Policy");
        Assert.True("DENY" == response.Header("X-Frame-Options"), $"{what}: X-Frame-Options");
        Assert.True("camera=(), geolocation=(), microphone=(), payment=(), usb=()" == response.Header("Permissions-Policy"), $"{what}: Permissions-Policy");
        Assert.True("same-origin" == response.Header("Cross-Origin-Opener-Policy"), $"{what}: Cross-Origin-Opener-Policy");
    }

    [Fact]
    public void The_policy_in_code_is_the_designed_one_and_allows_no_script()
    {
        Assert.Equal(ExpectedCsp, SiteEndpoints.ContentSecurityPolicy);
        Assert.Contains("script-src 'none'", SiteEndpoints.ContentSecurityPolicy);
        Assert.DoesNotContain("unsafe", SiteEndpoints.ContentSecurityPolicy);
    }

    [Fact]
    public async Task Every_kind_of_response_carries_the_security_headers()
    {
        var home = await factory.GetAsync(Http.Www + "/");
        var css = "/" + (await home.DocAsync()).QuerySelector("link[rel=stylesheet]")!.GetAttribute("href")!.TrimStart('/');
        var cases = new (string Name, string Url, HttpStatusCode Status)[]
        {
            ("home", Http.Www + "/", HttpStatusCode.OK),
            ("404", Http.Www + "/no-such-page", HttpStatusCode.NotFound),
            ("apex 301", "https://beautifuldayrealty.com/buy", HttpStatusCode.MovedPermanently),
            ("https redirect", "http://www.beautifuldayrealty.com/buy", HttpStatusCode.PermanentRedirect),
            ("stylesheet", Http.Www + css, HttpStatusCode.OK),
            ("healthz", Http.Www + "/healthz", HttpStatusCode.OK),
            ("robots", Http.Www + "/robots.txt", HttpStatusCode.OK),
            ("admin sign-in redirect", Http.Admin + "/admin", HttpStatusCode.Redirect),
            ("admin host 404", Http.Admin + "/buy", HttpStatusCode.NotFound),
            ("admin on www", Http.Www + "/admin", HttpStatusCode.NotFound),
        };
        foreach (var (name, url, status) in cases)
        {
            var response = await factory.GetAsync(url);
            Assert.True(status == response.StatusCode, $"{name}: expected {status}, got {response.StatusCode}");
            AssertSecurityHeaders(response, name);
        }
    }

    [Fact]
    public async Task Html_responses_say_no_transform_and_keep_their_own_cache_rules_otherwise()
    {
        foreach (var url in new[] { Http.Www + "/", Http.Www + "/buy", Http.Www + "/no-such-page", Http.Www + "/contact" })
        {
            var cache = (await factory.GetAsync(url)).Header("Cache-Control");
            Assert.Contains("no-transform", cache);
            Assert.True(cache.Contains("no-cache") || cache.Contains("no-store"), $"{url}: {cache}");
        }
        Assert.Contains("no-store", (await factory.GetAsync(Http.Www + "/healthz")).Header("Cache-Control"));
        Assert.DoesNotContain("no-transform", (await factory.GetAsync(Http.Www + "/robots.txt")).Header("Cache-Control"));
    }

    [Fact]
    public async Task Fingerprinted_assets_are_referenced_by_hashed_names_and_served_with_a_cache_header()
    {
        // The test host serves the build-time asset manifest, which marks everything no-cache; the publish manifest marks hashed files
        // immutable with a one-year lifetime. scripts/release-check.ps1 checks that on the real publish folder.
        var doc = await (await factory.GetAsync(Http.Www + "/")).DocAsync();
        // Font preloads use the path the stylesheet's @font-face requests (site.css is frozen and names unhashed font files); a hashed preload URL would be a second, wasted fetch and the late swap that shifts layout.
        var fonts = doc.QuerySelectorAll("link[rel=preload][as=font]").Select(l => l.GetAttribute("href")!).ToList();
        Assert.NotEmpty(fonts);
        Assert.All(fonts, h => Assert.StartsWith("/fonts/", h));
        var hrefs = doc.QuerySelectorAll("link[rel=stylesheet]").Select(l => "/" + l.GetAttribute("href")!.TrimStart('/')).ToList();
        Assert.NotEmpty(hrefs);
        foreach (var font in fonts) Assert.Equal(HttpStatusCode.OK, (await factory.GetAsync(Http.Www + font)).StatusCode);
        foreach (var href in hrefs)
        {
            Assert.Matches(@"\.[a-z0-9]{6,}\.(css|woff2)$", href);
            var response = await factory.GetAsync(Http.Www + href);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotEmpty(response.Header("Cache-Control"));
        }
    }

    [Fact]
    public async Task Hsts_lasts_30_days_by_default_without_subdomains_or_preload()
    {
        var header = (await factory.GetAsync(Http.Www + "/")).Header("Strict-Transport-Security");
        Assert.Equal("max-age=2592000", header);
    }

    [Fact]
    public async Task The_page_markup_needs_no_script_and_loads_nothing_from_another_origin_under_the_policy()
    {
        foreach (var path in new[] { "/", "/buy", "/contact", "/no-such-page" })
        {
            var doc = await (await factory.GetAsync(Http.Www + path)).DocAsync();
            Assert.Empty(doc.QuerySelectorAll("script[src]"));
            Assert.Empty(doc.QuerySelectorAll("script:not([type='application/ld+json'])"));
            Assert.Empty(doc.QuerySelectorAll("[style]"));
            Assert.Empty(doc.QuerySelectorAll("style"));
            Assert.Empty(doc.QuerySelectorAll("iframe,object,embed"));
            foreach (var attribute in doc.All.SelectMany(e => e.Attributes).Where(a => a.Name.StartsWith("on", StringComparison.Ordinal))) Assert.Fail("inline handler " + attribute.Name);
        }
    }
}

public class HstsSettingTests
{
    [Fact]
    public async Task The_lifetime_follows_Security_HstsDays()
    {
        using var f = new ProductionSiteFactory(x => x.Settings["Security:HstsDays"] = "365");
        Assert.Equal("max-age=31536000", (await f.GetAsync(Http.Www + "/")).Header("Strict-Transport-Security"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("731")]
    [InlineData("-5")]
    [InlineData("a year")]
    public void A_value_outside_1_to_730_days_fails_the_startup_checks_naming_the_setting(string value)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Security:HstsDays"] = value }).Build();
        var failures = StartupChecks.Configuration(config, new FakeHost(), new TrustedProxies(config));
        Assert.Contains(failures, f => f.Contains("Security:HstsDays"));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("30")]
    [InlineData("365")]
    [InlineData("730")]
    [InlineData("")]
    public void A_value_inside_the_range_or_none_is_accepted(string value)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Security:HstsDays"] = value }).Build();
        var failures = StartupChecks.Configuration(config, new FakeHost(), new TrustedProxies(config));
        Assert.DoesNotContain(failures, f => f.Contains("Security:HstsDays"));
    }

    private sealed class FakeHost : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "x";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    [Fact]
    public async Task A_bad_value_stops_a_production_host_with_the_startup_message()
    {
        using var f = new ProductionSiteFactory(x => x.Settings["Security:HstsDays"] = "9000");
        Assert.Contains("Security:HstsDays", Http.StartupFailure(f));
        await Task.CompletedTask;
    }
}

public class LaunchStateTests
{
    private sealed class Env(string name) : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "x";
        public string ContentRootPath { get; set; } = "";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    [Theory]
    [InlineData("Production", "true", true)]
    [InlineData("Production", "false", false)]
    [InlineData("Development", "true", false)]
    public void The_site_is_launched_only_in_production_with_the_setting_true(string environment, string value, bool expected)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Site:LaunchApproved"] = value }).Build();
        Assert.Equal(expected, new IndexingPolicy(new Env(environment), config).IsLaunched);
    }
}

public class SignInLimiterFactory : SiteFactory
{
    /// <summary>The real limit: no override.</summary>
    protected override string? LoginPermits => null;
}

public class SignInRateLimitTests(SignInLimiterFactory factory) : IClassFixture<SignInLimiterFactory>
{
    [Fact]
    public async Task The_eleventh_sign_in_post_inside_the_window_answers_429_and_other_paths_are_not_limited()
    {
        var client = AdminSession.NewClient(factory, "https://localhost");
        for (var i = 1; i <= 10; i++)
        {
            var response = await client.PostAsync("/account/login", new FormUrlEncodedContent([new("Email", "x@example.test"), new("Password", "wrong")]));
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }
        var limited = await client.PostAsync("/account/login", new FormUrlEncodedContent([new("Email", "x@example.test"), new("Password", "wrong")]));
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("600", limited.Headers.RetryAfter!.Delta!.Value.TotalSeconds.ToString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/account/login")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);
    }
}

public class BudgetTests
{
    [Fact]
    public void The_stylesheet_is_at_most_35_kb_compressed()
    {
        var bytes = File.ReadAllBytes(RepoRoot.Combine("src", "BeautifulDay.Web", "wwwroot", "css", "site.css"));
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.SmallestSize, leaveOpen: true)) gzip.Write(bytes);
        Assert.True(output.Length <= 35 * 1024, $"site.css is {output.Length} bytes gzipped");
    }
}

public class NotFoundTests
{
    private static async Task AssertFullNotFoundPageAsync(HttpResponseMessage response, string label)
    {
        Assert.True(response.StatusCode == HttpStatusCode.NotFound, $"{label}: {(int)response.StatusCode}");
        var doc = await response.DocAsync();
        Assert.True(doc.QuerySelector("main h1") is { } h1 && h1.TextContent.Trim() == "Page not found", $"{label}: heading");
        Assert.NotNull(doc.QuerySelector("header.site-header"));
        Assert.NotNull(doc.QuerySelector("footer.site-footer"));
        Assert.True(doc.QuerySelectorAll("main a.button").Length >= 2, $"{label}: buttons");
        Assert.Contains(doc.QuerySelectorAll("main a.button"), a => a.GetAttribute("href") == "/");
        Assert.Equal("Page not found | Beautiful Day Realty", doc.Title!.Trim());
        Assert.Empty(doc.QuerySelectorAll("link[rel=canonical]"));
        Assert.Single(doc.QuerySelectorAll("meta[name=robots]"));
    }

    [Theory]
    [InlineData("/does-not-exist")]
    [InlineData("/no/such/deep/path")]
    [InlineData("/Our-Team-Typo")]
    public async Task An_unmatched_url_is_the_first_request_to_a_cold_site_and_still_answers_the_full_branded_404(string path)
    {
        // A fresh host has an empty content cache: this is the case that used to render only the first, empty pass.
        using var f = new SiteFactory();
        await AssertFullNotFoundPageAsync(await f.CreateSiteClient().GetAsync(path), path);
    }

    [Fact]
    public async Task Production_answers_the_same_for_an_unmatched_url_and_the_not_found_url_itself()
    {
        using var f = new ProductionSiteFactory();
        await AssertFullNotFoundPageAsync(await f.GetAsync(Http.Www + "/does-not-exist"), "/does-not-exist");
        await AssertFullNotFoundPageAsync(await f.GetAsync(Http.Www + "/not-found"), "/not-found");
        Assert.Equal(HttpStatusCode.NotFound, (await f.GetAsync(Http.Www + "/css/missing.css")).StatusCode);
    }
}

public class LaunchGuardTests
{
    private static string Web(string rel) => RepoRoot.Combine("src", "BeautifulDay.Web", rel);

    [Fact]
    public void Production_configuration_is_launched_and_no_other_file_sets_it()
    {
        // Launch commit: change this expectation and appsettings.Production.json together, with the owner's approval named in the commit message.
        // Nothing else may change this value.
        using var json = JsonDocument.Parse(File.ReadAllText(Web("appsettings.Production.json")));
        Assert.True(json.RootElement.GetProperty("Site").GetProperty("LaunchApproved").GetBoolean()); // Launched 2026-12-09 on the owner's instruction.
        foreach (var other in new[] { "appsettings.json", "appsettings.Development.json" })
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Web(other)));
            Assert.False(doc.RootElement.TryGetProperty("Site", out var site) && site.TryGetProperty("LaunchApproved", out var value) && value.ValueKind == JsonValueKind.True, other);
        }
    }

    [Fact]
    public void Production_settings_have_no_search_address_and_no_secret_shaped_key()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Web("appsettings.Production.json")));
        Assert.Equal("", json.RootElement.GetProperty("Search").GetProperty("DefaultBaseUrl").GetString());
        static IEnumerable<string> Names(JsonElement e) => e.ValueKind != JsonValueKind.Object ? [] : e.EnumerateObject().SelectMany(p => Names(p.Value).Prepend(p.Name));
        Assert.DoesNotContain(Names(json.RootElement), n => Regex.IsMatch(n, "password|secret|token|apikey|connectionstring", RegexOptions.IgnoreCase));
    }

    [Fact]
    public void The_only_script_element_in_any_component_is_the_structured_data_one()
    {
        var offenders = Directory.EnumerateFiles(Web("Components"), "*.razor", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f).Contains("<script", StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFileName).ToList();
        Assert.Equal(["JsonLd.razor"], offenders);
        Assert.Contains("application/ld+json", File.ReadAllText(Web("Components/Shared/JsonLd.razor")));
    }

    [Fact]
    public void The_one_colour_literal_for_the_page_is_each_themes_theme_color_and_no_component_has_one()
    {
        var found = Directory.EnumerateFiles(Web("Components"), "*.razor", SearchOption.AllDirectories)
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"(?<![\w&/])#[0-9a-fA-F]{3,8}\b").Select(m => Path.GetFileName(f) + ":" + m.Value)).ToList();
        Assert.Empty(found); // S12: the theme color is part of each theme definition
        Assert.Contains("ThemeColor = \"#000000\"", File.ReadAllText(Web("Themes/ClassicTheme.cs")));
        Assert.Contains("<meta name=\"theme-color\" content=\"@theme.ThemeColor\"", File.ReadAllText(Web("Components/App.razor")));
    }

    [Fact]
    public void No_web_config_is_tracked_under_src()
    {
        var found = Directory.EnumerateFiles(RepoRoot.Combine("src"), "web.config", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")).ToList();
        Assert.Empty(found);
    }

    [Fact]
    public void Mail_and_lead_code_never_logs_a_lead_property_and_never_writes_to_the_console()
    {
        var files = Directory.EnumerateFiles(Web("Common/Email"), "*.cs")
            .Concat(Directory.EnumerateFiles(Web("Common"), "Lead*.cs"))
            .Concat([Web("Components/Shared/LeadForm.razor")])
            .Concat(Directory.EnumerateFiles(Web("Components/Admin"), "Lead*.razor")).ToList();
        Assert.True(files.Count >= 10);
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("Console.Write", text);
            foreach (Match call in Regex.Matches(text, @"\.Log(?:Trace|Debug|Information|Warning|Error|Critical)\(([^;]*?)\);", RegexOptions.Singleline))
            {
                Assert.False(Regex.IsMatch(call.Groups[1].Value, @"\b(?:lead|l|message|msg|row|mail)\.(?:Name|Email|Phone|Message|Body|Subject)\b", RegexOptions.IgnoreCase), $"{Path.GetFileName(file)}: {call.Value}");
            }
        }
    }
}
