using System.Net;
using System.Text;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BeautifulDay.Tests;

/// <summary>Stands in for the search service: records what was sent and answers with whatever the test set.</summary>
public sealed class FakeSearchHandler : HttpMessageHandler
{
    public sealed record Seen(HttpMethod Method, Uri Uri, string? Token, string Body);

    public List<Seen> Requests { get; } = [];
    public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

    public void Reset(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        lock (Requests) Requests.Clear();
        Respond = respond;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        lock (Requests)
        {
            Requests.Add(new Seen(request.Method, request.RequestUri!, request.Headers.TryGetValues(SearchAreaClient.TokenHeader, out var v) ? v.Single() : null, body));
        }
        return Respond(request);
    }

    public static HttpResponseMessage Json(HttpStatusCode code, string json) =>
        new(code) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}

public sealed class LogCapture : ILoggerProvider
{
    public List<string> Lines { get; } = [];
    public ILogger CreateLogger(string categoryName) => new Sink(this);
    public void Dispose() { }

    private sealed class Sink(LogCapture owner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (owner.Lines) owner.Lines.Add(formatter(state, exception) + (exception is null ? "" : " " + exception));
        }
    }
}

public class SearchAreaFactory : SiteFactory
{
    public const string Origin = "https://search.example.test";
    public const string Token = "area-test-token-0123456789-0123456789-abcdef";

    public FakeSearchHandler Fake { get; } = new();
    public LogCapture Logs { get; } = new();

    protected virtual string? ApiBaseUrl => Origin;
    protected virtual string? SettingsToken => Token;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        if (ApiBaseUrl is not null) builder.UseSetting("Search:ApiBaseUrl", ApiBaseUrl);
        if (SettingsToken is not null) builder.UseSetting("Search:SettingsToken", SettingsToken);
        builder.ConfigureServices(s => s.AddHttpClient(SearchAreaClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Fake));
        builder.ConfigureLogging(l => l.AddProvider(Logs));
    }
}

public sealed class SearchAreaUnconfiguredFactory : SearchAreaFactory
{
    protected override string? SettingsToken => null;
}

public sealed class SearchAreaHttpFactory : SearchAreaFactory
{
    protected override string? ApiBaseUrl => "http://search.example.test";
}

public class SearchAreaAdminTests(SearchAreaFactory factory) : IClassFixture<SearchAreaFactory>
{
    private const string Local = """{"source":"roam","everywhere":false,"parishes":["Terrebonne","Lafourche","St. Mary","Assumption"],"pending":false,"running":false,"lastSuccessUtc":"2026-12-10T20:15:00Z","lastPassFailed":false,"listings":2513,"byParish":[{"name":"Terrebonne","listings":1204},{"name":"Lafourche","listings":900},{"name":"St. Mary","listings":409},{"name":"Assumption","listings":0}]}""";
    private const string Everywhere = """{"source":"roam","everywhere":true,"parishes":[],"pending":false,"running":false,"lastSuccessUtc":"2026-12-10T20:15:00Z","lastPassFailed":false,"listings":33688,"byParish":[]}""";
    private const string Custom = """{"source":"roam","everywhere":false,"parishes":["East Baton Rouge","St. Mary"],"pending":true,"running":false,"lastSuccessUtc":null,"lastPassFailed":false,"listings":10,"byParish":[{"name":"East Baton Rouge","listings":0},{"name":"St. Mary","listings":10}]}""";

    private readonly Task<AdminSession> admin = AdminSession.SignedInAsync(factory);

    private FakeSearchHandler Fake => factory.Fake;

    private static IReadOnlyList<string> CheckedModes(AngleSharp.Html.Dom.IHtmlDocument doc) =>
        doc.QuerySelectorAll("input[name=Mode]").OfType<IHtmlInputElement>().Where(i => i.IsChecked).Select(i => i.Value).ToList();

    private async Task<AngleSharp.Html.Dom.IHtmlDocument> PageAsync(string json)
    {
        Fake.Reset(_ => FakeSearchHandler.Json(HttpStatusCode.OK, json));
        return await (await admin).GetDocAsync("/admin/search-area");
    }

    [Fact]
    public async Task An_anonymous_visitor_is_sent_to_sign_in_and_nothing_is_requested()
    {
        Fake.Reset(_ => FakeSearchHandler.Json(HttpStatusCode.OK, Local));
        var response = await AdminSession.Anonymous(factory).GetAsync("/admin/search-area");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/account/login", response.Headers.Location!.ToString());
        Assert.Empty(Fake.Requests);
    }

    [Fact]
    public async Task The_page_shows_the_status_and_preselects_local_parishes_and_the_navigation_links_to_it()
    {
        var doc = await PageAsync(Local);
        Assert.Equal("Listing area", doc.QuerySelector("h1")!.TextContent);
        Assert.Contains("Showing now: Terrebonne, Lafourche, St. Mary and Assumption. 2,513 listings. Last updated December 10 at 2:15 PM.", doc.QuerySelector("main")!.TextContent);
        Assert.Equal(["local"], CheckedModes(doc));
        Assert.Contains("No listings came back for this name. Check the spelling.", doc.QuerySelector("table")!.TextContent);
        Assert.Equal("Listing area", doc.QuerySelector("nav[aria-label=Admin] a[href='/admin/search-area']")!.TextContent);
        var request = Assert.Single(Fake.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(SearchAreaFactory.Origin + "/internal/sources/roam/area", request.Uri.ToString());
        Assert.Equal(SearchAreaFactory.Token, request.Token);
    }

    [Fact]
    public async Task Everywhere_preselects_all_and_shows_no_table()
    {
        var doc = await PageAsync(Everywhere);
        Assert.Equal(["all"], CheckedModes(doc));
        Assert.Contains("Showing now: everything the MLS covers. 33,688 listings.", doc.QuerySelector("main")!.TextContent);
        Assert.Null(doc.QuerySelector("table"));
    }

    [Fact]
    public async Task A_custom_list_preselects_the_third_choice_fills_the_box_and_shows_the_pending_notice()
    {
        var doc = await PageAsync(Custom);
        Assert.Equal(["list"], CheckedModes(doc));
        Assert.Equal("East Baton Rouge\nSt. Mary", ((IHtmlTextAreaElement)doc.QuerySelector("#Parishes")!).Value.Replace("\r\n", "\n"));
        Assert.Contains("Your change is saved. The search site is loading the new area.", doc.QuerySelector("main")!.TextContent);
        Assert.DoesNotContain("Check the spelling", doc.QuerySelector("table")!.TextContent);
    }

    [Fact]
    public async Task A_failed_last_pass_shows_the_retry_message()
    {
        var doc = await PageAsync(Local.Replace("\"lastPassFailed\":false", "\"lastPassFailed\":true"));
        Assert.Contains("The last update from the MLS did not finish.", doc.QuerySelector("main")!.TextContent);
    }

    [Theory]
    [InlineData("local", null, """{"parishes":["Terrebonne","Lafourche","St. Mary","Assumption"]}""")]
    [InlineData("all", "ignored", """{"parishes":[]}""")]
    [InlineData("list", "East Baton Rouge\r\n  St. Mary \r\n\r\nst. mary", """{"parishes":["East Baton Rouge","St. Mary"]}""")]
    public async Task Each_choice_posts_the_expected_json_with_the_token_and_redirects_to_the_saved_page(string mode, string? text, string expected)
    {
        Fake.Reset(r => FakeSearchHandler.Json(HttpStatusCode.OK, Local));
        var response = await (await admin).SubmitAsync("/admin/search-area", "search-area", new() { ["Mode"] = mode, ["Parishes"] = text });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/admin/search-area?saved=1", response.Headers.Location!.ToString().Replace("https://localhost", ""));
        var post = Fake.Requests.Single(r => r.Method == HttpMethod.Post);
        Assert.Equal(expected, post.Body);
        Assert.Equal(SearchAreaFactory.Token, post.Token);
        Assert.Equal(SearchAreaFactory.Origin + "/internal/sources/roam/area", post.Uri.ToString());
    }

    [Fact]
    public async Task A_rejected_list_shows_the_services_sentence_and_keeps_the_typed_text()
    {
        Fake.Reset(r => r.Method == HttpMethod.Post
            ? FakeSearchHandler.Json(HttpStatusCode.BadRequest, """{"error":"That parish name is not allowed."}""")
            : FakeSearchHandler.Json(HttpStatusCode.OK, Local));
        var response = await (await admin).SubmitAsync("/admin/search-area", "search-area", new() { ["Mode"] = "list", ["Parishes"] = "Bad<Name" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = await AdminSession.ParseAsync(response);
        Assert.Contains("That parish name is not allowed.", doc.QuerySelector(".error-summary")!.TextContent);
        Assert.Contains("That parish name is not allowed.", doc.QuerySelector("#Parishes-error")!.TextContent);
        Assert.Equal("Bad<Name", ((IHtmlTextAreaElement)doc.QuerySelector("#Parishes")!).Value);
        Assert.Equal(["list"], CheckedModes(doc));
    }

    [Fact]
    public async Task An_empty_list_and_a_list_over_twenty_are_refused_without_calling_the_service()
    {
        Fake.Reset(_ => FakeSearchHandler.Json(HttpStatusCode.OK, Local));
        var session = await admin;
        var empty = await AdminSession.ParseAsync(await session.SubmitAsync("/admin/search-area", "search-area", new() { ["Mode"] = "list", ["Parishes"] = " \n " }));
        Assert.Contains("Enter at least one parish, or pick one of the other choices.", empty.QuerySelector("#Parishes-error")!.TextContent);
        var many = string.Join("\n", Enumerable.Range(1, 21).Select(i => "Parish" + i));
        var over = await AdminSession.ParseAsync(await session.SubmitAsync("/admin/search-area", "search-area", new() { ["Mode"] = "list", ["Parishes"] = many }));
        Assert.NotNull(over.QuerySelector("#Parishes-error"));
        Assert.DoesNotContain(Fake.Requests, r => r.Method == HttpMethod.Post);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(302)]
    [InlineData(404)]
    [InlineData(-1)]
    public async Task A_failure_timeout_or_redirect_shows_the_did_not_answer_sentence(int status)
    {
        Fake.Reset(r => status == -1 ? throw new TaskCanceledException("timeout") : new HttpResponseMessage((HttpStatusCode)status));
        var response = await (await admin).SubmitAsync("/admin/search-area", "search-area", new() { ["Mode"] = "all" });
        // The page load itself also failed; the form still renders and the save is refused with the sentence.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = await AdminSession.ParseAsync(response);
        Assert.Contains("The search site did not answer. Nothing was changed. Try again in a minute.", doc.QuerySelector("#Mode-error")!.TextContent);
        Assert.Equal(["all"], CheckedModes(doc));
    }

    [Fact]
    public async Task The_token_appears_in_no_page_and_no_log_line()
    {
        var doc = await PageAsync(Local);
        Assert.DoesNotContain(SearchAreaFactory.Token, doc.DocumentElement.OuterHtml);
        Fake.Reset(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var response = await (await admin).SubmitAsync("/admin/search-area", "search-area", new() { ["Mode"] = "all" });
        Assert.DoesNotContain(SearchAreaFactory.Token, await response.Content.ReadAsStringAsync());
        lock (factory.Logs.Lines) Assert.DoesNotContain(factory.Logs.Lines, l => l.Contains(SearchAreaFactory.Token));
    }
}

public class SearchAreaUnconfiguredTests(SearchAreaUnconfiguredFactory factory) : IClassFixture<SearchAreaUnconfiguredFactory>
{
    [Fact]
    public async Task Without_a_token_the_page_says_so_has_no_form_and_makes_no_request()
    {
        var session = await AdminSession.SignedInAsync(factory);
        var doc = await session.GetDocAsync("/admin/search-area");
        Assert.Contains("This page is not connected to the search site yet.", doc.QuerySelector("main")!.TextContent);
        Assert.Null(doc.QuerySelector("main form"));
        Assert.Empty(factory.Fake.Requests);
    }
}

public class SearchAreaHttpOriginTests(SearchAreaHttpFactory factory) : IClassFixture<SearchAreaHttpFactory>
{
    [Fact]
    public async Task An_http_address_counts_as_not_configured()
    {
        var session = await AdminSession.SignedInAsync(factory);
        var doc = await session.GetDocAsync("/admin/search-area");
        Assert.Contains("This page is not connected to the search site yet.", doc.QuerySelector("main")!.TextContent);
        Assert.Null(doc.QuerySelector("main form"));
        Assert.Empty(factory.Fake.Requests);
    }
}

public class SearchAreaGuardTests
{
    private static IEnumerable<string> SourceFiles(string root) =>
        Directory.EnumerateFiles(RepoRoot.Combine(root), "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs") || f.EndsWith(".razor")) && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"));

    [Fact]
    public void Only_the_admin_page_the_client_and_startup_mention_the_search_area_client()
    {
        var allowed = new[] { "SearchArea.razor", "SearchAreaClient.cs", "Program.cs" };
        var hits = SourceFiles(Path.Combine("src", "BeautifulDay.Web"))
            .Where(f => File.ReadAllText(f).Contains("SearchAreaClient", StringComparison.Ordinal) || File.ReadAllText(f).Contains("search-area", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .Where(n => !allowed.Contains(n))
            .ToList();
        // The admin navigation names the page address only.
        Assert.Equal(["AdminLayout.razor"], hits);
        Assert.DoesNotContain("SearchAreaClient", File.ReadAllText(RepoRoot.Combine("src", "BeautifulDay.Web", "Components", "Admin", "AdminLayout.razor")));
    }

    [Fact]
    public void No_tracked_settings_file_holds_the_search_settings_token()
    {
        var files = Directory.EnumerateFiles(RepoRoot.Combine("src"), "appsettings*.json", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .ToList();
        Assert.NotEmpty(files);
        foreach (var file in files) Assert.DoesNotContain("SettingsToken", File.ReadAllText(file));
    }

    [Fact]
    public void Public_pages_never_call_the_search_service()
    {
        var offenders = SourceFiles(Path.Combine("src", "BeautifulDay.Web", "Components"))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}Admin{Path.DirectorySeparatorChar}"))
            .Where(f => File.ReadAllText(f).Contains("SearchAreaClient"))
            .ToList();
        Assert.Empty(offenders);
    }
}
