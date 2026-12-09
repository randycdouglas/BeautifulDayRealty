using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

internal static class Http
{
    public const string Www = "https://www.beautifuldayrealty.com";
    public const string Admin = "https://admin.beautifuldayrealty.com";
    public const string Siteasp = "https://site115684.siteasp.net";

    public static async Task<string> BodyAsync(this HttpResponseMessage r) => await r.Content.ReadAsStringAsync();

    public static async Task<AngleSharp.Html.Dom.IHtmlDocument> DocAsync(this HttpResponseMessage r) =>
        await new HtmlParser().ParseDocumentAsync(await r.BodyAsync(), default);

    public static string Header(this HttpResponseMessage r, string name) =>
        r.Headers.TryGetValues(name, out var v) || r.Content.Headers.TryGetValues(name, out v) ? string.Join(",", v) : "";

    public static bool Has(this HttpResponseMessage r, string name) => r.Headers.Contains(name) || r.Content.Headers.Contains(name);

    /// <summary>Builds the host and returns the startup failure message (found anywhere in the exception chain).</summary>
    public static string StartupFailure(ProductionSiteFactory factory)
    {
        var ex = Record.Exception(() => factory.CreateClient());
        Assert.NotNull(ex);
        for (var e = ex; e is not null; e = e.InnerException)
        {
            if (e is InvalidOperationException && e.Message.StartsWith(StartupChecks.Prefix, StringComparison.Ordinal)) return e.Message;
        }
        throw new Xunit.Sdk.XunitException("No startup-check failure in: " + ex);
    }
}

public class ProductionSeedingTests(ProductionSiteFactory factory) : IClassFixture<ProductionSiteFactory>
{
    [Fact]
    public async Task Empty_migrated_database_serves_home_and_every_s2_route_and_seeds_a_blank_search_address()
    {
        var home = await factory.GetAsync(Http.Www + "/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        Assert.Contains(Spec.Norm(Spec.SeedBlocks()["home.1.headline"]), Spec.Norm(System.Text.RegularExpressions.Regex.Replace(await home.BodyAsync(), "<[^>]+>", " ")).Replace("&#xA0;", " "), StringComparison.Ordinal);
        foreach (var route in Spec.Routes)
        {
            Assert.Equal(HttpStatusCode.OK, (await factory.GetAsync(Http.Www + route)).StatusCode);
        }
        await using var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        Assert.Equal("", (await db.SiteSettings.SingleAsync()).SearchBaseUrl); // S8 S-2: the search site is not live, so a fresh database ships no search link
    }
}

public class ProductionStartupFailureTests
{
    private static ProductionSiteFactory With(params (string Key, string Value)[] settings) =>
        new(f => { foreach (var (k, v) in settings) f.Settings[k] = v; });

    [Fact]
    public void A_database_with_a_pending_migration_stops_the_start_and_names_it_without_leaking_the_connection()
    {
        using var f = new ProductionSiteFactory(null, migrateTo: "20261208155735_InitialCreate");
        var message = Http.StartupFailure(f);
        Assert.StartsWith("Startup checks failed:", message);
        Assert.Contains("AddSeedSet", message);
        Assert.Contains("schema.sql", message);
        Assert.DoesNotContain(f.Database.Name, message);
        Assert.DoesNotContain("Trusted_Connection", message);
        Assert.DoesNotContain("pipe", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_database_that_does_not_answer_stops_the_start_without_leaking_the_connection()
    {
        using var f = new ProductionSiteFactory(null, createDatabase: false);
        var message = Http.StartupFailure(f);
        Assert.StartsWith("Startup checks failed:", message);
        Assert.Contains("database does not answer", message);
        Assert.DoesNotContain(f.Database.Name, message);
        Assert.DoesNotContain("Trusted_Connection", message);
    }

    [Theory]
    [InlineData("ConnectionStrings:Default", "Server=(localdb)\\MSSQLLocalDB;Database=x;Trusted_Connection=True")]
    [InlineData("ConnectionStrings:Default", "Server=REPLACE_ME;Database=x")]
    [InlineData("Site:CanonicalOrigin", "http://www.beautifuldayrealty.com")]
    [InlineData("Site:CanonicalOrigin", "https://www.beautifuldayrealty.com/path")]
    [InlineData("Site:CanonicalOrigin", "www.beautifuldayrealty.com")]
    [InlineData("Admin:Hosts:0", "")]
    [InlineData("Site:RedirectHosts:0", "www.beautifuldayrealty.com")]
    [InlineData("Site:RedirectHosts:0", "admin.beautifuldayrealty.com")]
    [InlineData("DataProtection:KeyPath", "REPLACE_WITH_ABSOLUTE_KEY_FOLDER_OUTSIDE_SITE_FOLDER")]
    [InlineData("DataProtection:KeyPath", "")]
    [InlineData("Media:Path", "REPLACE_WITH_ABSOLUTE_MEDIA_FOLDER_OUTSIDE_SITE_FOLDER")]
    [InlineData("Media:Path", "wwwroot/media")]
    [InlineData("ForwardedHeaders:KnownNetworks:0", "not-a-cidr")]
    [InlineData("ForwardedHeaders:KnownProxies:0", "not-an-ip")]
    public void One_fault_stops_the_start_and_the_message_names_the_key(string key, string value)
    {
        using var f = With((key, value));
        var message = Http.StartupFailure(f);
        var named = key.StartsWith("Site:RedirectHosts") ? "Site:RedirectHosts" : key.StartsWith("Admin:Hosts") ? "Admin:Hosts" : key.StartsWith("ForwardedHeaders:KnownNetworks") ? "ForwardedHeaders:KnownNetworks" : key.StartsWith("ForwardedHeaders:KnownProxies") ? "ForwardedHeaders:KnownProxies" : key;
        Assert.Contains(named, message);
        if (key != "ConnectionStrings:Default") Assert.Single(message.Split((char)10), l => l.StartsWith("- "));
    }

    [Fact]
    public void The_same_folder_for_keys_and_media_is_a_failure()
    {
        using var f = new ProductionSiteFactory(x => { x.Settings["DataProtection:KeyPath"] = Path.Combine(x.Temp, "same"); x.Settings["Media:Path"] = Path.Combine(x.Temp, "same", ".") ; });
        var message = Http.StartupFailure(f);
        Assert.Contains("two different folders", message);
    }

    [Fact]
    public void A_folder_that_cannot_be_written_fails_and_a_missing_folder_is_created()
    {
        using var f = new ProductionSiteFactory(x =>
        {
            Directory.CreateDirectory(x.Temp);
            File.WriteAllText(Path.Combine(x.Temp, "blocker"), "a file, not a folder");
            x.Settings["Media:Path"] = Path.Combine(x.Temp, "blocker", "media");
        });
        Assert.False(Directory.Exists(f.KeyFolder));
        var message = Http.StartupFailure(f);
        Assert.Contains("Media:Path", message);
        Assert.DoesNotContain("DataProtection:KeyPath", message);
        Assert.True(Directory.Exists(f.KeyFolder), "the missing key folder is created");
    }

    [Fact]
    public void Two_faults_are_both_listed()
    {
        using var f = With(("Site:CanonicalOrigin", "http://nope"), ("Media:Path", "REPLACE_X"));
        var message = Http.StartupFailure(f);
        Assert.Contains("Site:CanonicalOrigin", message);
        Assert.Contains("Media:Path", message);
        Assert.Equal(2, message.Split('\n').Count(l => l.StartsWith("- ")));
    }

    [Fact]
    public void Missing_folders_are_created_on_a_good_start()
    {
        using var f = new ProductionSiteFactory();
        Assert.False(Directory.Exists(f.KeyFolder));
        f.CreateClient();
        Assert.True(Directory.Exists(f.KeyFolder));
        Assert.True(Directory.Exists(f.MediaFolder));
    }
}

public class ProductionHostTests(ProductionSiteFactory factory) : IClassFixture<ProductionSiteFactory>
{
    [Theory]
    [InlineData("http://beautifuldayrealty.com/buy?a=1&b=%20x", "https://www.beautifuldayrealty.com/buy?a=1&b=%20x")]
    [InlineData("https://beautifuldayrealty.com/buy?a=1&b=%20x", "https://www.beautifuldayrealty.com/buy?a=1&b=%20x")]
    [InlineData("https://beautifuldayrealty.com/", "https://www.beautifuldayrealty.com/")]
    [InlineData("http://BeautifulDayRealty.COM:8080/sell", "https://www.beautifuldayrealty.com/sell")]
    public async Task Apex_gets_a_301_to_www_with_path_and_query_kept_exactly(string url, string location)
    {
        var response = await factory.GetAsync(url);
        Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.Equal(location, response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Apex_post_gets_a_308()
    {
        var response = await factory.SendAsync("http://beautifuldayrealty.com/buy?a=1", HttpMethod.Post);
        Assert.Equal(HttpStatusCode.PermanentRedirect, response.StatusCode);
        Assert.Equal("https://www.beautifuldayrealty.com/buy?a=1", response.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData(Http.Www)]
    [InlineData(Http.Admin)]
    [InlineData(Http.Siteasp)]
    public async Task Other_hosts_never_receive_a_host_redirect(string origin)
    {
        var response = await factory.GetAsync(origin + "/healthz");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task The_hosts_own_test_address_serves_the_public_site_with_a_canonical_link_on_www()
    {
        var response = await factory.GetAsync(Http.Siteasp + "/buy");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = await response.DocAsync();
        Assert.Equal("https://www.beautifuldayrealty.com/buy", doc.QuerySelector("link[rel=canonical]")!.GetAttribute("href"));
    }

    [Theory]
    [InlineData("/buy")]
    [InlineData("/contact")]
    [InlineData("/sitemap.xml")]
    [InlineData("/internal/diag")]
    public async Task Admin_only_host_answers_404_for_everything_that_is_not_admin_health_robots_or_assets(string path)
    {
        var response = await factory.GetAsync(Http.Admin + path, headers: (SiteEndpoints.InternalTokenHeader, ProductionSiteFactory.Token));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        if (path is "/buy" or "/contact" or "/sitemap.xml")
        {
            var body = await response.BodyAsync();
            Assert.Equal("Not found", body);
            Assert.DoesNotContain("<html", body, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Admin_only_host_serves_health_robots_and_static_assets()
    {
        Assert.Equal(HttpStatusCode.OK, (await factory.GetAsync(Http.Admin + "/healthz")).StatusCode);
        var robots = await factory.GetAsync(Http.Admin + "/robots.txt");
        Assert.Equal(HttpStatusCode.OK, robots.StatusCode);
        Assert.Contains("Disallow: /", await robots.BodyAsync());

        var doc = await (await factory.GetAsync(Http.Www + "/")).DocAsync();
        var css = "/" + doc.QuerySelector("link[rel=stylesheet]")!.GetAttribute("href")!.TrimStart('/');
        foreach (var path in new[] { css, "/fonts/dm-sans.woff2", "/fonts/cormorant-garamond.woff2", "/images/BeautifulDayRealty_logo.webp" })
        {
            Assert.Equal(HttpStatusCode.OK, (await factory.GetAsync(Http.Admin + path)).StatusCode);
        }
    }
}

public class ProductionProxyTests(ProductionSiteFactory factory) : IClassFixture<ProductionSiteFactory>
{
    private const string Trusted = "104.16.0.1";
    private const string Untrusted = "8.8.8.8";

    [Fact]
    public async Task Plain_http_from_an_untrusted_address_gets_a_308_to_https_without_a_port()
    {
        var response = await factory.GetAsync("http://www.beautifuldayrealty.com/buy?x=1", Untrusted);
        Assert.Equal(HttpStatusCode.PermanentRedirect, response.StatusCode);
        Assert.Equal("https://www.beautifuldayrealty.com/buy?x=1", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Plain_http_from_a_trusted_address_with_forwarded_proto_https_is_served()
    {
        var response = await factory.GetAsync("http://www.beautifuldayrealty.com/buy", Trusted, ("X-Forwarded-Proto", "https"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Forwarded_proto_https_from_an_untrusted_address_is_ignored()
    {
        var response = await factory.GetAsync("http://www.beautifuldayrealty.com/buy", Untrusted, ("X-Forwarded-Proto", "https"));
        Assert.Equal(HttpStatusCode.PermanentRedirect, response.StatusCode);
    }

    [Fact]
    public async Task Https_from_a_trusted_address_with_forwarded_proto_http_redirects_once_then_settles()
    {
        var first = await factory.GetAsync("https://www.beautifuldayrealty.com/buy", Trusted, ("X-Forwarded-Proto", "http"));
        Assert.Equal(HttpStatusCode.PermanentRedirect, first.StatusCode);
        var second = await factory.GetAsync(first.Headers.Location!.OriginalString, Trusted, ("X-Forwarded-Proto", "https"));
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
    }

    [Fact]
    public async Task Https_responses_carry_a_30_day_hsts_without_subdomains()
    {
        var response = await factory.GetAsync(Http.Www + "/buy");
        Assert.Equal("max-age=2592000", response.Header("Strict-Transport-Security"));
    }

    [Fact]
    public async Task Forwarded_for_and_host_never_change_the_client_address_or_host()
    {
        var response = await factory.GetAsync(Http.Www + "/internal/diag", Trusted,
            (SiteEndpoints.InternalTokenHeader, ProductionSiteFactory.Token), ("X-Forwarded-For", "9.9.9.9"), ("X-Forwarded-Host", "evil.example"));
        var body = await response.BodyAsync();
        Assert.Contains("client address: " + Trusted, body);
        Assert.Contains("host: www.beautifuldayrealty.com", body);
    }

    [Fact]
    public async Task With_both_switches_off_there_is_no_redirect_and_no_hsts()
    {
        using var f = new ProductionSiteFactory(x => { x.Settings["Security:HttpsRedirect"] = "false"; x.Settings["Security:Hsts"] = "false"; });
        var plain = await f.GetAsync("http://www.beautifuldayrealty.com/buy", "8.8.8.8");
        Assert.Equal(HttpStatusCode.OK, plain.StatusCode);
        var secure = await f.GetAsync(Http.Www + "/buy");
        Assert.False(secure.Has("Strict-Transport-Security"));
    }
}

public class TrustedProxyUnitTests
{
    private static IConfiguration Production() => new ConfigurationBuilder()
        .AddJsonFile(RepoRoot.Combine("src", "BeautifulDay.Web", "appsettings.Production.json")).Build();

    [Theory]
    [InlineData("104.16.0.1", true)]
    [InlineData("::ffff:104.16.0.1", true)]
    [InlineData("2606:4700::1", true)]
    [InlineData("8.8.8.8", false)]
    [InlineData("127.0.0.1", false)]
    [InlineData("::1", false)]
    public void Production_networks_trust_cloudflare_only(string address, bool expected)
    {
        var trusted = new TrustedProxies(Production());
        Assert.Empty(trusted.Errors);
        Assert.Equal(expected, trusted.IsTrusted(IPAddress.Parse(address)));
    }

    [Fact]
    public void Nothing_is_trusted_by_default_and_malformed_entries_are_reported()
    {
        Assert.False(new TrustedProxies(new ConfigurationBuilder().Build()).IsTrusted(IPAddress.Loopback));
        var bad = new TrustedProxies(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ForwardedHeaders:KnownNetworks:0"] = "10.0.0.0/99",
            ["ForwardedHeaders:KnownProxies:0"] = "nope",
            ["ForwardedHeaders:KnownProxies:1"] = "192.0.2.1",
        }).Build());
        Assert.Equal(2, bad.Errors.Count);
        Assert.True(bad.IsTrusted(IPAddress.Parse("192.0.2.1")));
    }

    private static readonly TrustedProxies Cf = new(Production());

    [Theory]
    [InlineData("104.16.0.1", "198.51.100.7", "198.51.100.7")]
    [InlineData("104.16.0.1", "2001:db8::7", "2001:db8::7")]
    [InlineData("8.8.8.8", "198.51.100.7", "8.8.8.8")]
    [InlineData("104.16.0.1", null, "104.16.0.1")]
    [InlineData("104.16.0.1", "", "104.16.0.1")]
    [InlineData("104.16.0.1", "not-an-ip", "104.16.0.1")]
    [InlineData("104.16.0.1", "1", "104.16.0.1")]
    [InlineData("104.16.0.1", "198.51.100.7, 198.51.100.8", "104.16.0.1")]
    public void Client_address_follows_the_header_only_from_a_trusted_remote(string remote, string? header, string expected)
    {
        var values = header is null ? default : new Microsoft.Extensions.Primitives.StringValues(header);
        Assert.Equal(IPAddress.Parse(expected), ClientAddress.Resolve(IPAddress.Parse(remote), values, Cf));
    }

    [Fact]
    public void A_multi_valued_header_is_ignored_and_forwarded_for_never_counts()
    {
        var two = new Microsoft.Extensions.Primitives.StringValues(["198.51.100.7", "198.51.100.8"]);
        Assert.Equal(IPAddress.Parse("104.16.0.1"), ClientAddress.Resolve(IPAddress.Parse("104.16.0.1"), two, Cf));

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("104.16.0.1");
        context.Request.Headers["X-Forwarded-For"] = "9.9.9.9";
        Assert.Equal(IPAddress.Parse("104.16.0.1"), ClientAddress.Resolve(context, Cf));
    }
}

public class ProductionOperationsTests
{
    [Fact]
    public async Task Healthz_is_200_with_the_database_up_and_503_after_it_is_dropped()
    {
        using var f = new ProductionSiteFactory();
        var ok = await f.GetAsync(Http.Www + "/healthz");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("Healthy", await ok.BodyAsync());
        f.Database.Dispose();
        var down = await f.GetAsync(Http.Www + "/healthz");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, down.StatusCode);
    }

    [Fact]
    public async Task Data_protection_keys_persist_and_a_second_host_reads_the_first_hosts_antiforgery_token()
    {
        using var first = new ProductionSiteFactory();
        first.CreateClient();
        var issuer = new DefaultHttpContext { RequestServices = first.Services };
        var tokens = first.Services.GetRequiredService<IAntiforgery>().GetAndStoreTokens(issuer);
        Assert.NotEmpty(Directory.GetFiles(first.KeyFolder, "key-*.xml"));
        var cookie = issuer.Response.Headers.SetCookie.ToString().Split(';')[0];

        using var second = new ProductionSiteFactory(x => { x.Settings["DataProtection:KeyPath"] = first.KeyFolder; });
        second.CreateClient();
        var validator = new DefaultHttpContext { RequestServices = second.Services };
        validator.Request.Method = "POST";
        validator.Request.Headers.Cookie = cookie;
        validator.Request.Headers["RequestVerificationToken"] = tokens.RequestToken;
        Assert.True(await second.Services.GetRequiredService<IAntiforgery>().IsRequestValidAsync(validator));
    }

    private static Task<HttpResponseMessage> Diag(ProductionSiteFactory f, string? token) =>
        f.GetAsync(Http.Www + "/internal/diag", null, token is null ? [] : [(SiteEndpoints.InternalTokenHeader, token)]);

    [Fact]
    public async Task Diag_is_404_without_the_right_header()
    {
        using var f = new ProductionSiteFactory();
        Assert.Equal(HttpStatusCode.NotFound, (await Diag(f, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Diag(f, "wrong")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Diag(f, ProductionSiteFactory.Token + "x")).StatusCode);
    }

    [Fact]
    public async Task Diag_is_404_when_the_configured_token_is_shorter_than_32_characters()
    {
        using var f = new ProductionSiteFactory(x => x.Settings["Internal:JobToken"] = "short-token");
        Assert.Equal(HttpStatusCode.NotFound, (await Diag(f, "short-token")).StatusCode);
    }

    [Fact]
    public async Task Diag_reports_the_labels_and_nothing_secret()
    {
        using var f = new ProductionSiteFactory();
        var response = await Diag(f, ProductionSiteFactory.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("text/plain", response.Header("Content-Type"));
        Assert.Contains("no-store", response.Header("Cache-Control"));
        var body = await response.BodyAsync();
        Assert.Contains("scheme: https", body);
        Assert.Contains("remote trusted: no", body);
        Assert.Contains("client address: " + ProductionSiteFactory.DefaultRemote, body);
        Assert.Contains($"key folder: {f.KeyFolder} (writable)", body);
        Assert.Contains($"media folder: {f.MediaFolder} (writable)", body);
        Assert.Contains("pending: 0", body);
        foreach (var secret in new[] { ProductionSiteFactory.Token, "Password", "User Id", "Trusted_Connection", f.Database.Name })
        {
            Assert.DoesNotContain(secret, body, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Diag_through_a_trusted_address_reports_the_header_address()
    {
        using var f = new ProductionSiteFactory();
        var response = await f.GetAsync(Http.Www + "/internal/diag", "104.16.0.1",
            (SiteEndpoints.InternalTokenHeader, ProductionSiteFactory.Token), ("CF-Connecting-IP", "198.51.100.7"), ("X-Forwarded-Proto", "https"));
        var body = await response.BodyAsync();
        Assert.Contains("remote trusted: yes", body);
        Assert.Contains("client address: 198.51.100.7", body);
    }
}

public class ProductionIndexingTests(UnlaunchedSiteFactory factory) : IClassFixture<UnlaunchedSiteFactory>
{
    [Theory]
    [InlineData("https://www.beautifuldayrealty.com/")]
    [InlineData("https://www.beautifuldayrealty.com/buy")]
    [InlineData("https://www.beautifuldayrealty.com/no-such-page")]
    [InlineData("http://beautifuldayrealty.com/buy")]
    [InlineData("https://www.beautifuldayrealty.com/healthz")]
    [InlineData("https://admin.beautifuldayrealty.com/")]
    public async Task Unlaunched_responses_carry_x_robots_tag(string url)
    {
        var response = await factory.GetAsync(url);
        Assert.Equal("noindex, nofollow", response.Header("X-Robots-Tag"));
    }

    [Fact]
    public async Task Unlaunched_static_asset_carries_x_robots_tag()
    {
        var doc = await (await factory.GetAsync(Http.Www + "/")).DocAsync();
        var css = "/" + doc.QuerySelector("link[rel=stylesheet]")!.GetAttribute("href")!.TrimStart('/');
        Assert.Matches(@"\.[a-z0-9]{6,}\.css$", css);
        Assert.Equal("noindex, nofollow", (await factory.GetAsync(Http.Www + css)).Header("X-Robots-Tag"));
    }

    [Theory]
    [InlineData("/buy")]
    [InlineData("/no-such-page")]
    public async Task Unlaunched_pages_have_exactly_one_robots_meta(string path)
    {
        var doc = await (await factory.GetAsync(Http.Www + path)).DocAsync();
        Assert.Single(doc.QuerySelectorAll("meta[name=robots]"));
    }

    [Fact]
    public async Task Unlaunched_robots_txt_disallows_everything()
    {
        Assert.Equal("User-agent: *\nDisallow: /\n", await (await factory.GetAsync(Http.Www + "/robots.txt")).BodyAsync());
    }
}

public class LaunchedIndexingTests(LaunchedSiteFactory factory) : IClassFixture<LaunchedSiteFactory>
{
    [Fact]
    public async Task On_www_nothing_is_closed_except_the_404_page_meta()
    {
        var home = await factory.GetAsync(Http.Www + "/");
        Assert.False(home.Has("X-Robots-Tag"));
        Assert.Empty((await home.DocAsync()).QuerySelectorAll("meta[name=robots]"));
        Assert.Empty((await (await factory.GetAsync(Http.Www + "/buy")).DocAsync()).QuerySelectorAll("meta[name=robots]"));

        var missing = await factory.GetAsync(Http.Www + "/no-such-page");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Single((await missing.DocAsync()).QuerySelectorAll("meta[name=robots]"));
    }

    [Fact]
    public async Task On_www_robots_txt_lists_the_four_prefixes()
    {
        var body = await (await factory.GetAsync(Http.Www + "/robots.txt")).BodyAsync();
        var lines = body.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains("User-agent: *", lines);
        foreach (var prefix in new[] { "/thanks/", "/admin", "/account", "/internal" }) Assert.Contains("Disallow: " + prefix, lines);
        Assert.DoesNotContain("Disallow: /", lines);
    }

    [Theory]
    [InlineData(Http.Admin)]
    [InlineData(Http.Siteasp)]
    public async Task Other_hosts_stay_closed(string origin)
    {
        Assert.Equal("noindex, nofollow", (await factory.GetAsync(origin + "/healthz")).Header("X-Robots-Tag"));
        Assert.Equal("User-agent: *\nDisallow: /\n", await (await factory.GetAsync(origin + "/robots.txt")).BodyAsync());
    }
}

public class DevelopmentIndexingTests
{
    [Fact]
    public async Task Development_with_launch_approved_is_still_not_indexable_and_host_rules_do_nothing()
    {
        using var f = new ProductionSiteFactory(x =>
        {
            x.Environment = "Development";
            x.Settings["Site:LaunchApproved"] = "true";
            x.Settings["Site:CanonicalOrigin"] = "https://www.beautifuldayrealty.com";
        });
        var response = await f.GetAsync(Http.Www + "/buy");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("noindex, nofollow", response.Header("X-Robots-Tag"));
        Assert.Single((await response.DocAsync()).QuerySelectorAll("meta[name=robots]"));
        Assert.Equal("User-agent: *\nDisallow: /\n", await (await f.GetAsync(Http.Www + "/robots.txt")).BodyAsync());
        Assert.Equal(HttpStatusCode.OK, (await f.GetAsync("http://beautifuldayrealty.com/buy")).StatusCode);
    }
}
