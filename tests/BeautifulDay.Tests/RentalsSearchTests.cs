using System.Net;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using BeautifulDay.Web.SearchContract;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BeautifulDay.Tests;

public class RentalSearchUnitTests
{
    private static SiteSnapshot Snap(string? mode) =>
        new(new SiteSettings(), new Dictionary<string, SitePage>(), mode is null ? new Dictionary<string, string>() : new Dictionary<string, string> { [RentalSearch.ModeKey] = mode }, [], []);

    [Fact]
    public void The_query_strings_equal_what_the_contract_writer_produces()
    {
        Assert.Equal(SearchQueryWriter.Write([new("type", "rental"), new("ours", "1")]), RentalSearch.Query(Snap("ours")));
        Assert.Equal(SearchQueryWriter.Write([new("type", "rental")]), RentalSearch.Query(Snap("all")));
    }

    [Theory]
    [InlineData(null, "all")]
    [InlineData("all", "all")]
    [InlineData("ours", "ours")]
    [InlineData("garbage", "all")]
    [InlineData("OURS", "all")]
    public void Anything_but_ours_means_all(string? stored, string expected) => Assert.Equal(expected, RentalSearch.Mode(Snap(stored)));

    [Fact]
    public void Only_the_mode_key_is_admin_only()
    {
        Assert.True(RentalSearch.IsAdminOnlyKey("rentals-search.mode"));
        Assert.False(RentalSearch.IsAdminOnlyKey("rentals.1.headline"));
    }
}

public class RentalsPageSearchLinkTests(SearchSiteFactory factory) : IClassFixture<SearchSiteFactory>
{
    private const string Search = "https://search.example.com";

    private async Task SetupAsync(string baseUrl, string key = "", string? mode = null)
    {
        await factory.UpdateSettingsAsync(s => { s.SearchBaseUrl = baseUrl; s.SearchAccountKey = key; s.SearchSendReturnUrl = true; });
        await factory.SetBlockAsync(RentalSearch.ModeKey, mode ?? "");
    }

    private static IReadOnlyList<IHtmlAnchorElement> Hero(AngleSharp.Html.Dom.IHtmlDocument doc) =>
        doc.QuerySelectorAll(".hero .actions a").OfType<IHtmlAnchorElement>().ToList();

    [Fact]
    public async Task With_the_address_set_and_no_choice_the_hero_links_to_all_rentals_and_the_inquiry_becomes_secondary()
    {
        await SetupAsync(Search);
        var doc = await factory.GetDocAsync("/rentals");
        var links = doc.QuerySelectorAll("a[href]").Where(a => a.GetAttribute("href")!.StartsWith(Search, StringComparison.Ordinal)).ToList();
        var search = Assert.Single(links);
        Assert.Equal(Search + "/search?type=rental&returnUrl=https%3A%2F%2Fwww.example-realty.com%2Frentals", search.GetAttribute("href"));
        Assert.Contains("Search Rentals", search.TextContent);
        var ask = Hero(doc).Single(a => a.TextContent.Contains("Ask About Rentals"));
        Assert.Contains("button--secondary", ask.ClassName);
        Assert.Equal(search.TextContent.Contains("Search Rentals"), Hero(doc).First().TextContent.Contains("Search Rentals")); // the search link comes first
    }

    [Fact]
    public async Task Our_rentals_only_links_with_ours_and_says_so()
    {
        await SetupAsync(Search, mode: "ours");
        var doc = await factory.GetDocAsync("/rentals");
        var search = Assert.Single(doc.QuerySelectorAll("a[href]"), a => a.GetAttribute("href")!.StartsWith(Search, StringComparison.Ordinal));
        Assert.StartsWith(Search + "/search?type=rental&ours=1", search.GetAttribute("href"));
        Assert.Contains("See Our Rentals", search.TextContent);
    }

    [Fact]
    public async Task A_garbage_choice_means_all_rentals()
    {
        await SetupAsync(Search, mode: "everything!");
        var doc = await factory.GetDocAsync("/rentals");
        var search = Assert.Single(doc.QuerySelectorAll("a[href]"), a => a.GetAttribute("href")!.StartsWith(Search, StringComparison.Ordinal));
        Assert.StartsWith(Search + "/search?type=rental&", search.GetAttribute("href"));
        Assert.DoesNotContain("ours", search.GetAttribute("href"));
    }

    [Fact]
    public async Task The_account_key_follows_the_query()
    {
        await SetupAsync(Search, "beautifulday", "ours");
        var doc = await factory.GetDocAsync("/rentals");
        var href = Assert.Single(doc.QuerySelectorAll("a[href]"), a => a.GetAttribute("href")!.StartsWith(Search, StringComparison.Ordinal)).GetAttribute("href")!;
        Assert.StartsWith(Search + "/search?type=rental&ours=1&account=beautifulday", href);
    }

    [Fact]
    public async Task With_the_address_blank_there_is_no_search_link_and_the_inquiry_stays_primary()
    {
        await SetupAsync("", mode: "ours");
        var doc = await factory.GetDocAsync("/rentals");
        Assert.DoesNotContain(doc.QuerySelectorAll("a[href]"), a => a.GetAttribute("href")!.Contains("search.", StringComparison.OrdinalIgnoreCase));
        var ask = Assert.Single(Hero(doc));
        Assert.Equal("button", ask.ClassName);
        Assert.Contains("/contact?interest=rentals", ask.GetAttribute("href"));
    }
}

public class RentalsSearchFactory : SiteFactory
{
    public const string Origin = "https://search.example.test";
    public const string Token = "rentals-test-token-0123456789-0123456789-abcdef";

    public FakeSearchHandler Fake { get; } = new();
    public LogCapture Logs { get; } = new();

    protected virtual string? SettingsToken => Token;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Search:ApiBaseUrl", Origin);
        if (SettingsToken is not null) builder.UseSetting("Search:SettingsToken", SettingsToken);
        builder.ConfigureServices(s => s.AddHttpClient(SearchOfficeClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Fake));
        builder.ConfigureLogging(l => l.AddProvider(Logs));
    }

    public async Task<string?> ModeBlockAsync()
    {
        await using var db = await Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        return (await db.ContentBlocks.FirstOrDefaultAsync(b => b.Key == RentalSearch.ModeKey))?.Text;
    }

    public async Task ClearModeBlockAsync()
    {
        await using (var db = await Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync())
        {
            await db.ContentBlocks.Where(b => b.Key == RentalSearch.ModeKey).ExecuteDeleteAsync();
        }
        Services.GetRequiredService<SiteContent>().Invalidate();
    }
}

public sealed class RentalsSearchUnconfiguredFactory : RentalsSearchFactory
{
    protected override string? SettingsToken => null;
}

public class RentalsSearchAdminTests(RentalsSearchFactory factory) : IClassFixture<RentalsSearchFactory>
{
    private const string Configured = """{"tenant":"beautifulday","officeIds":["B12345"],"configured":[{"id":"B12345","name":"Beautiful Day Realty","listings":14,"rentals":3}],"matchedOn":"Beautiful Day Realty","matches":[{"id":"B12345","name":"Beautiful Day Realty","listings":14,"rentals":3},{"id":"B99999","name":"Beautiful Day Realty Annex","listings":2,"rentals":0}]}""";
    private const string NoOffice = """{"tenant":"beautifulday","officeIds":[],"configured":[],"matchedOn":"Beautiful Day Realty","matches":[]}""";
    private const string NoRentals = """{"tenant":"beautifulday","officeIds":["B12345"],"configured":[{"id":"B12345","name":"Beautiful Day Realty","listings":14,"rentals":0}],"matchedOn":"Beautiful Day Realty","matches":[]}""";
    private const string NoListings = """{"tenant":"beautifulday","officeIds":["B00000"],"configured":[{"id":"B00000","name":null,"listings":0,"rentals":0}],"matchedOn":"Beautiful Day Realty","matches":[]}""";

    private readonly Task<AdminSession> admin = AdminSession.SignedInAsync(factory);
    private FakeSearchHandler Fake => factory.Fake;

    private static IReadOnlyList<string> CheckedModes(IHtmlDocument doc) =>
        doc.QuerySelectorAll("input[name=Mode]").OfType<IHtmlInputElement>().Where(i => i.IsChecked).Select(i => i.Value).ToList();

    private async Task<IHtmlDocument> PageAsync(string json, string path = "/admin/rentals-search")
    {
        Fake.Reset(_ => FakeSearchHandler.Json(HttpStatusCode.OK, json));
        return await (await admin).GetDocAsync(path);
    }

    [Fact]
    public async Task An_anonymous_visitor_is_sent_to_sign_in_and_nothing_is_requested()
    {
        Fake.Reset(_ => FakeSearchHandler.Json(HttpStatusCode.OK, Configured));
        var response = await AdminSession.Anonymous(factory).GetAsync("/admin/rentals-search");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/account/login", response.Headers.Location!.ToString());
        Assert.Empty(Fake.Requests);
    }

    [Fact]
    public async Task The_page_shows_the_status_the_table_and_the_choice_and_navigation_links_to_it()
    {
        await factory.ClearModeBlockAsync();
        var doc = await PageAsync(Configured);
        var text = doc.QuerySelector("main")!.TextContent;
        Assert.Equal("Rentals search", doc.QuerySelector("h1")!.TextContent);
        Assert.Contains("Your office (B12345, Beautiful Day Realty) has 14 listings on the search site right now. 3 are rentals.", text);
        Assert.Equal(["all"], CheckedModes(doc));
        Assert.Equal("B12345", ((IHtmlInputElement)doc.QuerySelector("#OfficeIds")!).Value);
        Assert.Contains("Offices on the search site matching “Beautiful Day Realty”", doc.QuerySelector("table caption")!.TextContent);
        Assert.Equal(2, doc.QuerySelectorAll("table tbody tr").Length);
        Assert.Equal("Rentals search", doc.QuerySelector("nav[aria-label=Admin] a[href='/admin/rentals-search']")!.TextContent);
        var request = Assert.Single(Fake.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(RentalsSearchFactory.Origin + "/internal/tenants/beautifulday/offices", request.Uri.ToString());
        Assert.Equal(RentalsSearchFactory.Token, request.Token);
    }

    [Fact]
    public async Task Each_status_sentence_matches_the_design()
    {
        Assert.Contains("No office ID is saved yet.", (await PageAsync(NoOffice)).QuerySelector("main")!.TextContent);
        var empty = await PageAsync(NoOffice);
        Assert.Contains("No office on the search site has a name containing “Beautiful Day Realty”. Try a shorter name.", empty.QuerySelector("main")!.TextContent);
        Assert.Null(empty.QuerySelector("table"));
        Assert.Contains("Your office has no rentals on the search site right now.", (await PageAsync(NoRentals)).QuerySelector("main")!.TextContent);
        Assert.Contains("No listings came back for B00000. Check the ID.", (await PageAsync(NoListings)).QuerySelector("main")!.TextContent);
    }

    [Fact]
    public async Task The_lookup_form_sends_the_typed_name()
    {
        var doc = await PageAsync(Configured, "/admin/rentals-search?find=Bayou");
        var request = Assert.Single(Fake.Requests);
        Assert.Equal(RentalsSearchFactory.Origin + "/internal/tenants/beautifulday/offices?name=Bayou", request.Uri.ToString());
        Assert.Equal("Bayou", ((IHtmlInputElement)doc.QuerySelector("#find")!).Value);
        Assert.Equal("get", doc.QuerySelector("form[method=get]")!.GetAttribute("method"));
    }

    [Fact]
    public async Task Choosing_ours_with_an_ID_posts_the_ID_with_the_token_stores_the_choice_and_redirects()
    {
        Fake.Reset(_ => FakeSearchHandler.Json(HttpStatusCode.OK, Configured));
        var response = await (await admin).SubmitAsync("/admin/rentals-search", "rentals-search", new() { ["Mode"] = "ours", ["OfficeIds"] = "B12345" });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/admin/rentals-search?saved=1", response.Headers.Location!.ToString().Replace("https://localhost", ""));
        var post = Fake.Requests.Single(r => r.Method == HttpMethod.Post);
        Assert.Equal("""{"officeIds":["B12345"]}""", post.Body);
        Assert.Equal(RentalsSearchFactory.Token, post.Token);
        Assert.Equal(RentalsSearchFactory.Origin + "/internal/tenants/beautifulday/offices", post.Uri.ToString());
        Assert.Equal("ours", await factory.ModeBlockAsync());
    }

    [Fact]
    public async Task Several_IDs_are_split_and_de_duplicated_and_choosing_all_stores_all()
    {
        Fake.Reset(_ => FakeSearchHandler.Json(HttpStatusCode.OK, Configured));
        var response = await (await admin).SubmitAsync("/admin/rentals-search", "rentals-search", new() { ["Mode"] = "all", ["OfficeIds"] = "B12345, b12345  L000050" });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("""{"officeIds":["B12345","L000050"]}""", Fake.Requests.Single(r => r.Method == HttpMethod.Post).Body);
        Assert.Equal("all", await factory.ModeBlockAsync());
    }

    [Fact]
    public async Task Ours_without_an_ID_and_more_than_five_IDs_are_refused_without_calling_the_service()
    {
        await factory.ClearModeBlockAsync();
        Fake.Reset(_ => FakeSearchHandler.Json(HttpStatusCode.OK, Configured));
        var session = await admin;
        var none = await AdminSession.ParseAsync(await session.SubmitAsync("/admin/rentals-search", "rentals-search", new() { ["Mode"] = "ours", ["OfficeIds"] = " " }));
        Assert.Contains("Enter your office's MLS ID, or choose All rentals in our area.", none.QuerySelector("#OfficeIds-error")!.TextContent);
        var many = await AdminSession.ParseAsync(await session.SubmitAsync("/admin/rentals-search", "rentals-search", new() { ["Mode"] = "all", ["OfficeIds"] = "A1,A2,A3,A4,A5,A6" }));
        Assert.Contains("Enter no more than 5 office IDs.", many.QuerySelector("#OfficeIds-error")!.TextContent);
        Assert.DoesNotContain(Fake.Requests, r => r.Method == HttpMethod.Post);
        Assert.Null(await factory.ModeBlockAsync());
    }

    [Fact]
    public async Task A_rejected_ID_shows_the_services_sentence_keeps_the_text_and_stores_nothing()
    {
        await factory.ClearModeBlockAsync();
        Fake.Reset(r => r.Method == HttpMethod.Post
            ? FakeSearchHandler.Json(HttpStatusCode.BadRequest, """{"error":"'B 1' has a character an office ID cannot have."}""")
            : FakeSearchHandler.Json(HttpStatusCode.OK, Configured));
        var response = await (await admin).SubmitAsync("/admin/rentals-search", "rentals-search", new() { ["Mode"] = "ours", ["OfficeIds"] = "B&1" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = await AdminSession.ParseAsync(response);
        Assert.Contains("has a character an office ID cannot have.", doc.QuerySelector("#OfficeIds-error")!.TextContent);
        Assert.Equal("B&1", ((IHtmlInputElement)doc.QuerySelector("#OfficeIds")!).Value);
        Assert.Equal(["ours"], CheckedModes(doc));
        Assert.Null(await factory.ModeBlockAsync());
    }

    [Theory]
    [InlineData(500)]
    [InlineData(302)]
    [InlineData(-1)]
    public async Task A_failure_or_timeout_shows_the_did_not_answer_sentence_and_stores_nothing(int status)
    {
        await factory.ClearModeBlockAsync();
        Fake.Reset(_ => status == -1 ? throw new TaskCanceledException("timeout") : new HttpResponseMessage((HttpStatusCode)status));
        var response = await (await admin).SubmitAsync("/admin/rentals-search", "rentals-search", new() { ["Mode"] = "all", ["OfficeIds"] = "B12345" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = await AdminSession.ParseAsync(response);
        Assert.Contains("The search site did not answer. Nothing was changed. Try again in a minute.", doc.QuerySelector("#Mode-error")!.TextContent);
        Assert.Null(await factory.ModeBlockAsync());
    }

    [Fact]
    public async Task The_token_appears_in_no_page_and_no_log_line()
    {
        var doc = await PageAsync(Configured);
        Assert.DoesNotContain(RentalsSearchFactory.Token, doc.DocumentElement.OuterHtml);
        Fake.Reset(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var response = await (await admin).SubmitAsync("/admin/rentals-search", "rentals-search", new() { ["Mode"] = "all" });
        Assert.DoesNotContain(RentalsSearchFactory.Token, await response.Content.ReadAsStringAsync());
        lock (factory.Logs.Lines) Assert.DoesNotContain(factory.Logs.Lines, l => l.Contains(RentalsSearchFactory.Token));
    }

    [Fact]
    public async Task The_mode_block_never_appears_in_the_content_editor()
    {
        Fake.Reset(_ => FakeSearchHandler.Json(HttpStatusCode.OK, Configured));
        await (await admin).SubmitAsync("/admin/rentals-search", "rentals-search", new() { ["Mode"] = "ours", ["OfficeIds"] = "B12345" });
        Assert.Equal("ours", await factory.ModeBlockAsync());
        var groups = await (await admin).GetDocAsync("/admin/content");
        Assert.DoesNotContain(groups.QuerySelectorAll("a").Select(a => a.GetAttribute("href")), h => h is not null && h.StartsWith("/admin/content/rentals-search"));
        var response = await (await admin).GetAsync("/admin/content/rentals-search");
        Assert.DoesNotContain("rentals-search.mode", await response.Content.ReadAsStringAsync());
        var rentals = await (await admin).GetAsync("/admin/content/rentals");
        Assert.DoesNotContain("rentals-search.mode", await rentals.Content.ReadAsStringAsync());
    }
}

public class RentalsSearchUnconfiguredTests(RentalsSearchUnconfiguredFactory factory) : IClassFixture<RentalsSearchUnconfiguredFactory>
{
    [Fact]
    public async Task Without_a_token_the_page_says_so_has_no_form_and_makes_no_request()
    {
        var session = await AdminSession.SignedInAsync(factory);
        var doc = await session.GetDocAsync("/admin/rentals-search");
        Assert.Contains("This page is not connected to the search site yet.", doc.QuerySelector("main")!.TextContent);
        Assert.Null(doc.QuerySelector("main form"));
        Assert.Empty(factory.Fake.Requests);
    }
}

public class RentalsSearchGuardTests
{
    private static IEnumerable<string> SourceFiles(string root) =>
        Directory.EnumerateFiles(RepoRoot.Combine(root), "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs") || f.EndsWith(".razor")) && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));

    [Fact]
    public void Only_the_admin_page_the_client_and_startup_mention_the_search_office_client()
    {
        var allowed = new[] { "RentalsSearch.razor", "SearchOfficeClient.cs", "Program.cs" };
        var hits = SourceFiles(Path.Combine("src", "BeautifulDay.Web"))
            .Where(f => File.ReadAllText(f).Contains("SearchOfficeClient", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .Where(n => !allowed.Contains(n))
            .ToList();
        Assert.Empty(hits);
    }

    [Fact]
    public void Public_pages_never_call_the_search_service_for_offices()
    {
        var offenders = SourceFiles(Path.Combine("src", "BeautifulDay.Web", "Components"))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}Admin{Path.DirectorySeparatorChar}"))
            .Where(f => File.ReadAllText(f).Contains("SearchOfficeClient"))
            .ToList();
        Assert.Empty(offenders);
    }

    [Fact]
    public void The_rentals_page_does_not_name_the_link_builder()
    {
        Assert.DoesNotContain("SearchLinkBuilder", File.ReadAllText(RepoRoot.Combine("src", "BeautifulDay.Web", "Components", "Pages", "Rentals.razor")));
    }
}
