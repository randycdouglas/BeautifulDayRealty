using System.Net;
using Microsoft.Extensions.Configuration;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

internal static class AdminRoutes
{
    public static readonly string[] Static =
    [
        "/admin", "/admin/settings", "/admin/pages", "/admin/pages/buy", "/admin/content", "/admin/content/home",
        "/admin/faqs", "/admin/faqs/new", "/admin/media", "/admin/team", "/admin/notice", "/account/password",
    ];
}

public class AdminAccessTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Unauthenticated_requests_redirect_to_sign_in(string path)
    {
        var response = await AdminSession.Anonymous(factory).GetAsync(path);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = AdminSession.Location(response)!;
        Assert.StartsWith("/account/login?returnUrl=", location);
        Assert.Equal(path, Uri.UnescapeDataString(location["/account/login?returnUrl=".Length..]));
    }

    public static TheoryData<string> Routes() => new(AdminRoutes.Static.Concat(["/admin/faqs/1", "/admin/faqs/1/delete", "/admin/media/1", "/admin/media/1/delete", "/admin/team/1", "/admin/team/1/approve", "/admin/team/1/hide"]));

    [Fact]
    public async Task The_sign_in_page_is_open_and_has_one_h1_and_an_antiforgery_token()
    {
        var doc = await AdminSession.Anonymous(factory).GetDocAsync("/account/login");
        Assert.Single(doc.QuerySelectorAll("h1"));
        Assert.NotNull(doc.QuerySelector("form input[name=__RequestVerificationToken]"));
        Assert.Equal("noindex", doc.QuerySelector("meta[name=robots]")!.GetAttribute("content"));
        Assert.Empty(doc.QuerySelectorAll("a[href='/buy']")); // no public chrome
    }

    [Fact]
    public async Task Signing_in_reaches_the_dashboard_and_signing_out_ends_the_session()
    {
        var admin = await AdminSession.SignedInAsync(factory);
        var dashboard = await admin.GetAsync("/admin");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
        Assert.Contains("no-store", dashboard.Headers.CacheControl!.ToString());

        var doc = await AdminSession.ParseAsync(dashboard);
        var signOut = doc.QuerySelectorAll("form").OfType<IHtmlFormElement>().Single(f => f.GetAttribute("action") == "/account/logout");
        var response = await admin.PostFormAsync(signOut, "/admin", []);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await admin.GetAsync("/admin")).StatusCode);
    }

    [Fact]
    public async Task A_wrong_password_is_refused_without_saying_which_part_was_wrong()
    {
        var session = AdminSession.Anonymous(factory);
        var wrongPassword = await session.SubmitAsync("/account/login", "login", new() { ["Email"] = SiteFactory.AdminEmail, ["Password"] = "wrong-password-0000" });
        var unknownUser = await session.SubmitAsync("/account/login", "login", new() { ["Email"] = "nobody@example.test", ["Password"] = "wrong-password-0000" });
        foreach (var response in new[] { wrongPassword, unknownUser })
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var doc = await AdminSession.ParseAsync(response);
            Assert.Contains("not accepted", doc.QuerySelector(".error-summary")!.TextContent);
        }
        Assert.Equal(HttpStatusCode.Redirect, (await session.GetAsync("/admin")).StatusCode);
    }

    [Theory]
    [InlineData("//evil.example/x")]
    [InlineData("https://evil.example/")]
    [InlineData("/buy")]
    public async Task Sign_in_never_redirects_outside_admin(string returnUrl)
    {
        var session = AdminSession.Anonymous(factory);
        var response = await session.SubmitAsync("/account/login?returnUrl=" + Uri.EscapeDataString(returnUrl), "login",
            new() { ["Email"] = SiteFactory.AdminEmail, ["Password"] = SiteFactory.AdminPassword });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/admin", AdminSession.Location(response));
    }

    [Fact]
    public async Task Sign_in_returns_to_the_page_that_was_asked_for()
    {
        var session = AdminSession.Anonymous(factory);
        var response = await session.SubmitAsync("/account/login?returnUrl=%2Fadmin%2Fsettings", "login",
            new() { ["Email"] = SiteFactory.AdminEmail, ["Password"] = SiteFactory.AdminPassword });
        Assert.Equal("/admin/settings", AdminSession.Location(response));
    }

    [Fact]
    public async Task Every_admin_form_carries_an_antiforgery_token()
    {
        var admin = await AdminSession.SignedInAsync(factory);
        foreach (var path in AdminRoutes.Static)
        {
            var doc = await admin.GetDocAsync(path);
            var forms = doc.QuerySelectorAll("form").Where(f => string.Equals(f.GetAttribute("method"), "post", StringComparison.OrdinalIgnoreCase)).ToList();
            Assert.NotEmpty(forms);
            foreach (var form in forms) Assert.NotNull(form.QuerySelector("input[name=__RequestVerificationToken]"));
            Assert.Single(doc.QuerySelectorAll("h1"));
        }
    }

    [Theory]
    [InlineData("/admin/settings", "settings")]
    [InlineData("/admin/pages/buy", "page")]
    [InlineData("/admin/content/buy", "content")]
    [InlineData("/admin/faqs/new", "faq")]
    [InlineData("/admin/media", "media-upload")]
    [InlineData("/admin/team/1", "team-edit")]
    [InlineData("/admin/team/1/hide", "team-hide")]
    [InlineData("/account/password", "change-password")]
    public async Task A_post_without_the_antiforgery_token_is_rejected_and_changes_nothing(string path, string handler)
    {
        var admin = await AdminSession.SignedInAsync(factory);
        var response = await admin.PostBareAsync(path + "?handler=" + handler, new() { ["_handler"] = handler, ["Title"] = "Hacked", ["LegalName"] = "Hacked", ["Question"] = "Hacked" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        factory.Services.GetRequiredService<SiteContent>().Invalidate();
        var snapshot = await factory.Services.GetRequiredService<SiteContent>().GetAsync();
        Assert.NotEqual("Hacked", snapshot.Settings.LegalName);
        Assert.NotEqual("Hacked", snapshot.Page("buy")!.Title);
    }

    [Fact]
    public async Task The_logout_post_needs_a_token_too()
    {
        var admin = await AdminSession.SignedInAsync(factory);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostBareAsync("/account/logout", [])).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/admin")).StatusCode);
    }

    [Fact]
    public async Task Unknown_admin_items_are_404()
    {
        var admin = await AdminSession.SignedInAsync(factory);
        foreach (var path in new[] { "/admin/pages/nope", "/admin/content/nope", "/admin/faqs/9999", "/admin/media/9999", "/admin/nothing-here" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(path)).StatusCode);
        }
    }

    [Fact]
    public async Task Public_pages_do_not_load_the_admin_stylesheet_and_admin_pages_do()
    {
        var home = await factory.GetDocAsync("/");
        Assert.DoesNotContain(home.QuerySelectorAll("link[rel=stylesheet]"), l => l.GetAttribute("href")!.Contains("admin"));
        var admin = await AdminSession.SignedInAsync(factory);
        var dashboard = await admin.GetDocAsync("/admin");
        Assert.Contains(dashboard.QuerySelectorAll("link[rel=stylesheet]"), l => l.GetAttribute("href")!.Contains("admin"));
    }
}

public class AdminLockoutTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    [Fact]
    public async Task Five_failures_lock_the_account_even_for_the_right_password()
    {
        var session = AdminSession.Anonymous(factory);
        for (var i = 0; i < 5; i++)
        {
            var response = await session.SubmitAsync("/account/login", "login", new() { ["Email"] = SiteFactory.AdminEmail, ["Password"] = "wrong-password-" + i });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        var locked = await session.SubmitAsync("/account/login", "login", new() { ["Email"] = SiteFactory.AdminEmail, ["Password"] = SiteFactory.AdminPassword });
        Assert.Equal(HttpStatusCode.OK, locked.StatusCode); // no redirect: refused
        Assert.Equal(HttpStatusCode.Redirect, (await session.GetAsync("/admin")).StatusCode);

        await using var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        var user = await db.Users.SingleAsync();
        Assert.True(user.LockoutEnd > DateTimeOffset.UtcNow);
    }
}

public class AdminPasswordTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private const string NewPassword = "Another-test-password-678";

    [Fact]
    public async Task Changing_the_password_validates_then_takes_effect()
    {
        var admin = await AdminSession.SignedInAsync(factory);

        var wrong = await admin.SubmitAsync("/account/password", "change-password", new() { ["Current"] = "not-my-password-1", ["New"] = NewPassword, ["Confirm"] = NewPassword });
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);
        Assert.NotNull((await AdminSession.ParseAsync(wrong)).QuerySelector(".error-summary"));

        var mismatch = await admin.SubmitAsync("/account/password", "change-password", new() { ["Current"] = SiteFactory.AdminPassword, ["New"] = NewPassword, ["Confirm"] = "different" });
        Assert.Contains("do not match", await mismatch.Content.ReadAsStringAsync());

        var tooShort = await admin.SubmitAsync("/account/password", "change-password", new() { ["Current"] = SiteFactory.AdminPassword, ["New"] = "short", ["Confirm"] = "short" });
        Assert.Contains("at least 12 characters", await tooShort.Content.ReadAsStringAsync());

        var ok = await admin.SubmitAsync("/account/password", "change-password", new() { ["Current"] = SiteFactory.AdminPassword, ["New"] = NewPassword, ["Confirm"] = NewPassword });
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/admin")).StatusCode); // still signed in

        var fresh = AdminSession.Anonymous(factory);
        var old = await fresh.SubmitAsync("/account/login", "login", new() { ["Email"] = SiteFactory.AdminEmail, ["Password"] = SiteFactory.AdminPassword });
        Assert.Equal(HttpStatusCode.OK, old.StatusCode);
        var next = await fresh.SubmitAsync("/account/login", "login", new() { ["Email"] = SiteFactory.AdminEmail, ["Password"] = NewPassword });
        Assert.Equal(HttpStatusCode.Redirect, next.StatusCode);
    }
}

public class AdminBootstrapTests
{
    [Fact]
    public async Task The_first_admin_is_created_once_from_configuration_and_holds_the_Admin_role()
    {
        using var factory = new SiteFactory();
        _ = factory.Services;
        await Web.Common.AdminBootstrap.RunAsync(factory.Services, new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Admin:Email"] = "second@example.test", ["Admin:Password"] = "Second-test-password-123" }).Build());
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var admins = await users.GetUsersInRoleAsync("Admin");
        var only = Assert.Single(admins); // the second run found an admin and did nothing
        Assert.Equal(SiteFactory.AdminEmail, only.Email);
        Assert.NotEqual(SiteFactory.AdminPassword, only.PasswordHash); // hashed, never stored as typed
    }

    [Fact]
    public async Task Without_configuration_the_site_starts_and_no_admin_exists()
    {
        using var factory = new NoAdminSiteFactory();
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateSiteClient().GetAsync("/")).StatusCode);
        using var scope = factory.Services.CreateScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>().GetUsersInRoleAsync("Admin"));
        Assert.Equal(HttpStatusCode.Redirect, (await AdminSession.Anonymous(factory).GetAsync("/admin")).StatusCode);
    }

    [Fact]
    public async Task A_password_that_is_too_short_creates_nobody_and_does_not_stop_the_site()
    {
        using var factory = new WeakPasswordSiteFactory();
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateSiteClient().GetAsync("/")).StatusCode);
        using var scope = factory.Services.CreateScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>().GetUsersInRoleAsync("Admin"));
    }
}
