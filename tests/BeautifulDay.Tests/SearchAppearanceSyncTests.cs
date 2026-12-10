using System.Net;
using System.Text.Json;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using BeautifulDay.Web.Themes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

public class SearchAppearanceFactory : SearchAreaFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Search:AppearanceRetrySeconds", "0"); // the worker stays off in tests
        builder.ConfigureServices(s => s.AddHttpClient(SearchAppearanceClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Fake));
    }
}

public sealed class SearchAppearanceUnconfiguredFactory : SearchAppearanceFactory
{
    protected override string? SettingsToken => null;
}

public class SearchAppearanceSyncTests(SearchAppearanceFactory factory) : IClassFixture<SearchAppearanceFactory>
{
    private FakeSearchHandler Fake => factory.Fake;
    private SearchAppearanceSync Sync => factory.Services.GetRequiredService<SearchAppearanceSync>();
    private readonly Task<AdminSession> admin = AdminSession.SignedInAsync(factory);

    private static HttpResponseMessage Ok(string theme) =>
        FakeSearchHandler.Json(HttpStatusCode.OK, $$"""{"tenant":"beautifulday","theme":"{{theme}}","known":["classic","signature"]}""");

    private static HttpResponseMessage Echo(HttpRequestMessage r) =>
        Ok(JsonDocument.Parse(r.Content!.ReadAsStringAsync().Result).RootElement.GetProperty("theme").GetString()!);

    private async Task ResetAsync(string? theme = null, string? ack = null, Func<HttpRequestMessage, HttpResponseMessage>? respond = null)
    {
        var db = factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>();
        await using (var ctx = await db.CreateDbContextAsync())
        {
            await ctx.ContentBlocks.Where(b => b.Key == ThemeSettings.Key || b.Key == ThemeSettings.SearchAckKey).ExecuteDeleteAsync();
            if (theme is not null) ctx.ContentBlocks.Add(new ContentBlock { Key = ThemeSettings.Key, Text = theme });
            if (ack is not null) ctx.ContentBlocks.Add(new ContentBlock { Key = ThemeSettings.SearchAckKey, Text = ack });
            await ctx.SaveChangesAsync();
        }
        factory.Services.GetRequiredService<SiteContent>().Invalidate();
        Fake.Reset(respond ?? Echo);
        factory.Logs.Lines.Clear();
    }

    private async Task<string?> AckAsync() => ThemeSettings.SearchAck(await factory.Services.GetRequiredService<SiteContent>().GetAsync());

    private async Task<IHtmlDocument> PageAsync() => await (await admin).GetDocAsync("/admin/appearance");

    private static string Text(IHtmlDocument d) => d.QuerySelector("main")!.TextContent;

    private async Task AssertThemeSavedAsync(string key) =>
        Assert.Equal(key, ThemeSettings.Stored(await factory.Services.GetRequiredService<SiteContent>().GetAsync()));

    [Fact]
    public async Task Using_signature_posts_the_theme_with_the_token_sets_the_ack_and_shows_the_in_sync_line()
    {
        await ResetAsync();
        var response = await (await admin).SubmitAsync("/admin/appearance/use/signature", "appearance-use", new());
        Assert.Equal("/admin/appearance?saved=1", AdminSession.Location(response));
        var request = Assert.Single(Fake.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(SearchAreaFactory.Origin + "/internal/tenants/beautifulday/appearance", request.Uri.ToString());
        Assert.Equal(SearchAreaFactory.Token, request.Token);
        Assert.Equal("""{"theme":"signature"}""", request.Body);
        Assert.Equal("signature", await AckAsync());
        var doc = await PageAsync();
        Assert.Contains("The listing search uses the same look.", Text(doc));
        Assert.Null(doc.QuerySelector("p.notice"));
        Assert.Single(Fake.Requests); // viewing the page makes no request
    }

    [Theory]
    [InlineData("500")]
    [InlineData("404")]
    [InlineData("timeout")]
    [InlineData("mismatch")]
    public async Task When_the_search_site_fails_the_theme_is_still_saved_and_the_page_says_it_is_pending(string failure)
    {
        await ResetAsync(respond: r => failure switch
        {
            "500" => new HttpResponseMessage(HttpStatusCode.InternalServerError),
            "404" => new HttpResponseMessage(HttpStatusCode.NotFound),
            "timeout" => throw new TaskCanceledException(),
            _ => Ok("classic"),
        });
        var response = await (await admin).SubmitAsync("/admin/appearance/use/signature", "appearance-use", new());
        Assert.Equal("/admin/appearance?saved=1", AdminSession.Location(response));
        await AssertThemeSavedAsync("signature");
        Assert.Null(await AckAsync());
        var text = Text(await PageAsync());
        Assert.Contains("The listing search has not switched to Signature", text);
        Assert.Contains("This is retried every few minutes.", text);
        Assert.DoesNotContain("uses the same look", text);
        Assert.DoesNotContain(factory.Logs.Lines, l => l.Contains(SearchAreaFactory.Token));
    }

    [Fact]
    public async Task A_later_push_and_one_worker_pass_recover_a_pending_look()
    {
        await ResetAsync("signature", respond: _ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Assert.Equal(SearchSyncKind.DidNotAnswer, (await Sync.PushAsync()).Kind);
        Assert.Null(await AckAsync());

        Fake.Reset(Echo);
        var pass = await Sync.RetryIfPendingAsync();
        Assert.Equal(SearchSyncKind.Synced, pass!.Kind);
        Assert.Equal("signature", await AckAsync());
        Assert.Single(Fake.Requests);

        Assert.Null(await Sync.RetryIfPendingAsync()); // nothing pending: no request
        Assert.Single(Fake.Requests);

        await ResetAsync("signature", respond: Echo);
        Assert.Equal(SearchSyncKind.Synced, (await Sync.PushAsync()).Kind);
        Assert.Equal("signature", await AckAsync());
    }

    [Fact]
    public async Task Update_now_reports_each_outcome_in_plain_words()
    {
        await ResetAsync("signature", ack: "classic", respond: _ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var session = await admin;
        var down = await AdminSession.ParseAsync(await session.SubmitAsync("/admin/appearance", "appearance-sync", new()));
        Assert.Contains(SearchAppearanceClient.DidNotAnswer, Text(down));
        Assert.Contains("has not switched to Signature", Text(down));

        Fake.Reset(_ => FakeSearchHandler.Json(HttpStatusCode.BadRequest, """{"error":"The search site does not have a look called 'signature'."}"""));
        var rejected = await AdminSession.ParseAsync(await session.SubmitAsync("/admin/appearance", "appearance-sync", new()));
        Assert.Contains("The listing search does not have this look yet. Tell your web developer.", Text(rejected));
        Assert.Null(rejected.QuerySelector("form[action*=appearance-sync]"));

        Fake.Reset(Echo);
        var ok = await session.SubmitAsync("/admin/appearance", "appearance-sync", new());
        Assert.Equal("/admin/appearance?saved=1", AdminSession.Location(ok));
        Assert.Equal("signature", await AckAsync());
        Assert.Contains("The listing search uses the same look.", Text(await PageAsync()));
    }

    [Fact]
    public async Task Switching_back_pushes_classic()
    {
        await ResetAsync("signature", ack: "signature");
        var response = await (await admin).SubmitAsync("/admin/appearance", "appearance-classic", new());
        Assert.Equal("/admin/appearance?saved=1", AdminSession.Location(response));
        Assert.Equal("""{"theme":"classic"}""", Assert.Single(Fake.Requests).Body);
        Assert.Equal("classic", await AckAsync());
    }

    [Fact]
    public async Task The_ack_key_is_hidden_from_content_editors_and_is_not_seeded()
    {
        await ResetAsync("signature", ack: "signature");
        Assert.True(ThemeSettings.IsAdminOnlyKey(ThemeSettings.SearchAckKey));
        var session = await admin;
        foreach (var path in new[] { "/admin/content", "/admin/content/site" })
        {
            Assert.DoesNotContain("site.theme.search", await (await session.GetAsync(path)).Content.ReadAsStringAsync());
        }
    }
}

public class SearchAppearanceUnconfiguredTests(SearchAppearanceUnconfiguredFactory factory) : IClassFixture<SearchAppearanceUnconfiguredFactory>
{
    [Fact]
    public async Task Without_the_connection_settings_nothing_is_requested_and_the_page_has_no_sync_lines()
    {
        var session = await AdminSession.SignedInAsync(factory);
        var response = await session.SubmitAsync("/admin/appearance/use/signature", "appearance-use", new());
        Assert.Equal("/admin/appearance?saved=1", AdminSession.Location(response));
        var doc = await session.GetDocAsync("/admin/appearance");
        Assert.DoesNotContain("listing search", doc.QuerySelector("main")!.TextContent);
        Assert.Null(doc.QuerySelectorAll("form").FirstOrDefault(f => f.QuerySelector("input[name=_handler]")?.GetAttribute("value") == "appearance-sync"));
        Assert.Empty(factory.Fake.Requests);
        var sync = factory.Services.GetRequiredService<SearchAppearanceSync>();
        Assert.Equal(SearchSyncKind.NotConfigured, (await sync.PushAsync()).Kind);
        Assert.Null(await sync.RetryIfPendingAsync());
        Assert.Empty(factory.Fake.Requests);
    }
}
