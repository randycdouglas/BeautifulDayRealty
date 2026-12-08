using System.Net;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

/// <summary>Production with a bootstrap admin (throwaway values for a throwaway database).</summary>
public sealed class AdminProductionSiteFactory : ProductionSiteFactory
{
    public AdminProductionSiteFactory()
    {
        Settings["Admin:Email"] = SiteFactory.AdminEmail;
        Settings["Admin:Password"] = SiteFactory.AdminPassword;
    }
}

public class ProductionAdminTests(AdminProductionSiteFactory factory) : IClassFixture<AdminProductionSiteFactory>
{
    private const string AdminOrigin = "https://admin.beautifuldayrealty.com";

    private AdminSession AdminHostSession() => new(AdminSession.NewClient(factory, AdminOrigin));

    [Theory]
    [InlineData("https://www.beautifuldayrealty.com")]
    [InlineData("https://site115684.siteasp.net")]
    public async Task Admin_and_account_are_404_on_every_host_that_is_not_an_admin_host(string origin)
    {
        foreach (var path in new[] { "/admin", "/admin/settings", "/admin/media/1", "/account/login", "/account/password" })
        {
            var response = await factory.GetAsync(origin + path);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Null(response.Headers.Location);
        }
        // A sign-in post to the public host is not an admin sign-in either.
        var post = await factory.SendAsync(origin + "/account/login", HttpMethod.Post);
        Assert.True(post.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest, post.StatusCode.ToString());
        Assert.False(post.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(c => c.StartsWith(".BeautifulDay.Admin")));
    }

    [Fact]
    public async Task The_admin_host_sends_the_root_to_admin_and_admin_to_sign_in()
    {
        var root = await factory.GetAsync(AdminOrigin + "/");
        Assert.Equal(HttpStatusCode.Redirect, root.StatusCode);
        Assert.Equal("/admin", AdminSession.Location(root));
        Assert.True(root.Headers.Contains("X-Robots-Tag"));

        var admin = await factory.GetAsync(AdminOrigin + "/admin");
        Assert.Equal(HttpStatusCode.Redirect, admin.StatusCode);
        Assert.Equal("/account/login?returnUrl=%2Fadmin", AdminSession.Location(admin));

        var login = await factory.GetAsync(AdminOrigin + "/account/login");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Contains("no-store", login.Headers.CacheControl!.ToString());
        Assert.Equal("noindex, nofollow", login.Headers.GetValues("X-Robots-Tag").Single());
    }

    [Fact]
    public async Task The_admin_host_still_hides_public_pages_and_diagnostics()
    {
        foreach (var path in new[] { "/buy", "/contact", "/sitemap.xml", "/internal/diag" })
        {
            var response = await factory.GetAsync(AdminOrigin + path, headers: (Web.Common.SiteEndpoints.InternalTokenHeader, ProductionSiteFactory.Token));
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("Not found", await response.BodyAsync());
        }
    }

    [Fact]
    public async Task Signing_in_on_the_admin_host_sets_a_secure_http_only_cookie_and_reaches_the_dashboard()
    {
        var admin = AdminHostSession();
        var response = await admin.SubmitAsync("/account/login", "login", new() { ["Email"] = SiteFactory.AdminEmail, ["Password"] = SiteFactory.AdminPassword });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/admin", AdminSession.Location(response));
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(".BeautifulDay.Admin="));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);

        var dashboard = await admin.GetAsync("/admin");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
        var doc = await AdminSession.ParseAsync(dashboard);
        Assert.Contains("Not ready to launch", doc.QuerySelector(".status")!.TextContent);
        // G7 is open until the launch commit sets Site:LaunchApproved; the production file ships it false.
        Assert.Contains(doc.QuerySelectorAll(".checklist__item--open"), i => i.TextContent.Contains("G7:"));
        // Production has the live domains configured, so G6 is met from configuration.
        Assert.Contains(doc.QuerySelectorAll(".checklist__item--done"), i => i.TextContent.Contains("G6:"));
    }

    [Fact]
    public async Task A_photograph_uploaded_on_the_admin_host_is_served_from_the_media_folder_on_both_hosts()
    {
        var admin = AdminHostSession();
        await admin.SubmitAsync("/account/login", "login", new() { ["Email"] = SiteFactory.AdminEmail, ["Password"] = SiteFactory.AdminPassword });
        var seeded = Directory.GetFiles(factory.MediaFolder, "*.webp"); // the V1 stock photographs
        var upload = await admin.SubmitAsync("/admin/media", "media-upload", new() { ["Alt"] = "A production test photograph.", ["Source"] = "OwnerSupplied", ["IsDecorative"] = null }, ("File", "p.jpg", TestImages.Make(900, 600)));
        Assert.Equal(HttpStatusCode.Redirect, upload.StatusCode);

        var files = Directory.GetFiles(factory.MediaFolder, "*.webp").Except(seeded).ToArray();
        Assert.Equal(3, files.Length); // 480, 800, 900
        var name = Path.GetFileName(files[0]);

        foreach (var origin in new[] { AdminOrigin, "https://www.beautifuldayrealty.com" })
        {
            var response = await factory.GetAsync($"{origin}/media/{name}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("image/webp", response.Content.Headers.ContentType!.MediaType);
        }
        // An unknown name on the admin host is the application's 404, not the plain admin-gate text: the path itself is allowed.
        var missing = await factory.GetAsync($"{AdminOrigin}/media/00000000000000000000000000000000-480.webp");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.NotEqual("Not found", await missing.BodyAsync());

        // A hero photograph chosen on the admin host shows on the www page.
        var doc = await admin.GetDocAsync("/admin/pages/sell");
        var option = ((IHtmlSelectElement)doc.QuerySelector("#HeroMediaId")!).Options.First(o => o.Value.Length > 0).Value;
        Assert.Equal(HttpStatusCode.Redirect, (await admin.SubmitAsync("/admin/pages/sell", "page", new() { ["HeroMediaId"] = option })).StatusCode);
        var sell = await (await factory.GetAsync("https://www.beautifuldayrealty.com/sell")).DocAsync();
        Assert.StartsWith("/media/", sell.QuerySelector("img.hero-image")!.GetAttribute("src"));
        Assert.Equal("noindex", sell.QuerySelector("meta[name=robots]")!.GetAttribute("content")); // still unlaunched
    }

    [Fact]
    public async Task The_first_admin_exists_after_startup_in_production()
    {
        using var scope = factory.Services.CreateScope();
        _ = factory.Client();
        var admins = await scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>().GetUsersInRoleAsync("Admin");
        Assert.Equal(SiteFactory.AdminEmail, Assert.Single(admins).Email);
    }
}

public class ProductionStartupWithoutAdminTests
{
    [Fact]
    public async Task Production_starts_and_serves_the_public_site_with_no_admin_configured()
    {
        using var factory = new ProductionSiteFactory();
        var home = await factory.GetAsync("https://www.beautifuldayrealty.com/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        using var scope = factory.Services.CreateScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>().GetUsersInRoleAsync("Admin"));
        Assert.Equal(HttpStatusCode.Redirect, (await factory.GetAsync("https://admin.beautifuldayrealty.com/admin")).StatusCode);
    }
}
