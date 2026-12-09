using System.Net;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using BeautifulDay.Web.Themes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

/// <summary>Preview on the admin host, never on www (S12 section 8 and 10.3), against the production-style site with both hosts.</summary>
public class ThemePreviewTests(AdminProductionSiteFactory factory) : IClassFixture<AdminProductionSiteFactory>
{
    private const string Admin = "https://admin.beautifuldayrealty.com";
    private const string Www = "https://www.beautifuldayrealty.com";

    private AdminSession AdminHost() => new(AdminSession.NewClient(factory, Admin));

    private async Task<AdminSession> SignedInAdminHostAsync()
    {
        var admin = AdminHost();
        var login = await admin.SubmitAsync("/account/login", "login", new() { ["Email"] = SiteFactory.AdminEmail, ["Password"] = SiteFactory.AdminPassword });
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return admin;
    }

    private async Task<HttpResponseMessage> StartPreviewAsync(AdminSession admin, string theme = "signature")
    {
        var doc = await admin.GetDocAsync("/admin/appearance");
        var form = doc.QuerySelectorAll("form").OfType<IHtmlFormElement>().Single(f => f.GetAttribute("action") == "/admin/appearance/preview" && f.QuerySelector("input[name=theme]")!.GetAttribute("value") == theme);
        return await admin.PostFormAsync(form, "/admin/appearance", new());
    }

    private Task SetPublishedAsync(string key) => ThemeSettings.SaveAsync(factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>(), factory.Services.GetRequiredService<SiteContent>(), factory.Services.GetRequiredService<ThemeRegistry>(), key);

    private static string BodyClass(AngleSharp.Html.Dom.IHtmlDocument doc) => doc.Body!.GetAttribute("class") ?? "";

    [Fact]
    public async Task A_forged_cookie_on_www_changes_nothing()
    {
        await SetPublishedAsync("classic");
        var plain = await factory.GetAsync(Www + "/");
        var forged = await factory.GetAsync(Www + "/", headers: ("Cookie", ThemePreview.CookieName + "=signature"));
        Assert.Equal(HttpStatusCode.OK, forged.StatusCode);
        Assert.Equal(await plain.BodyAsync(), await forged.BodyAsync());
        Assert.False(forged.Headers.CacheControl!.NoStore);
        Assert.DoesNotContain("preview-bar", await forged.BodyAsync());
    }

    [Fact]
    public async Task The_admin_host_hides_public_pages_without_a_cookie_when_signed_out_and_for_an_unknown_id()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await factory.GetAsync(Admin + "/buy")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.GetAsync(Admin + "/buy", headers: ("Cookie", ThemePreview.CookieName + "=signature"))).StatusCode); // signed out
        var admin = await SignedInAdminHostAsync();
        var unknown = await admin.Client.SendAsync(new HttpRequestMessage(HttpMethod.Get, "/buy") { Headers = { { "Cookie", ThemePreview.CookieName + "=nope" } } });
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Contains(unknown.Headers.GetValues("Set-Cookie"), c => c.StartsWith(ThemePreview.CookieName + "=") && c.Contains("expires=", StringComparison.OrdinalIgnoreCase)); // the cookie is deleted
    }

    [Fact]
    public async Task A_signed_in_admin_previews_the_whole_site_while_www_stays_on_the_published_theme_and_closing_ends_it()
    {
        await SetPublishedAsync("classic");
        var admin = await SignedInAdminHostAsync();
        var started = await StartPreviewAsync(admin);
        Assert.Equal(HttpStatusCode.SeeOther, started.StatusCode);
        Assert.Equal("/", AdminSession.Location(started));
        var cookie = started.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(ThemePreview.CookieName + "="));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);

        foreach (var path in new[] { "/", "/buy" })
        {
            var response = await admin.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl!.NoStore);
            Assert.Contains("noindex", response.Headers.GetValues("X-Robots-Tag").Single());
            var doc = await AdminSession.ParseAsync(response);
            Assert.Equal("bdr-signature", BodyClass(doc));
            var bar = doc.QuerySelector("aside.preview-bar")!;
            Assert.Contains("Preview of Signature", bar.TextContent);
            Assert.Contains("Visitors still see Classic. Forms do not send from a preview.", bar.TextContent);
            Assert.Equal("/admin/appearance/use/signature", bar.QuerySelector("a")!.GetAttribute("href"));
            Assert.Equal("/admin/appearance/preview/stop", bar.QuerySelector("form")!.GetAttribute("action"));
            Assert.NotNull(doc.QuerySelector("meta[name=robots][content=noindex]"));
        }

        // Isolation: www still serves the published theme.
        Assert.DoesNotContain("bdr-signature", await (await factory.GetAsync(Www + "/")).BodyAsync());

        // A form sent from a preview saves nothing: 303 back to the same page.
        int Leads() { using var scope = factory.Services.CreateScope(); return scope.ServiceProvider.GetRequiredService<SiteDbContext>().Leads.Count(); }
        var before = Leads();
        var post = await admin.PostBareAsync("/contact", new() { ["Name"] = "Pat" });
        Assert.Equal(HttpStatusCode.SeeOther, post.StatusCode);
        Assert.Equal("/contact", AdminSession.Location(post));
        Assert.Equal(before, Leads());

        // The sitemap and diagnostics behave as without a preview.
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/sitemap.xml")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/internal/diag")).StatusCode);

        // Admin pages are never themed.
        var appearance = await admin.GetDocAsync("/admin/appearance");
        Assert.Equal("", BodyClass(appearance));
        Assert.Null(appearance.QuerySelector("aside.preview-bar"));

        // Previewing the theme in use says so.
        await SetPublishedAsync("signature");
        var same = await AdminSession.ParseAsync(await admin.GetAsync("/"));
        Assert.Contains($"This is {SignatureTheme.Definition.DisplayName}, the theme visitors see now.", same.QuerySelector("aside.preview-bar")!.TextContent);
        Assert.Null(same.QuerySelector("aside.preview-bar a"));
        await SetPublishedAsync("classic");

        // Close preview: the cookie is deleted and the admin host answers 404 for public paths again.
        var stop = await admin.PostFormAsync((await same_form(admin)), "/", new());
        Assert.Equal(HttpStatusCode.SeeOther, stop.StatusCode);
        Assert.Equal("/admin/appearance", AdminSession.Location(stop));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/buy")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await admin.GetAsync("/")).StatusCode);
    }

    private static async Task<IHtmlFormElement> same_form(AdminSession admin)
    {
        var doc = await admin.GetDocAsync("/");
        return doc.QuerySelectorAll("form").OfType<IHtmlFormElement>().Single(f => f.GetAttribute("action") == "/admin/appearance/preview/stop");
    }

    [Fact]
    public async Task The_preview_endpoints_need_a_token_a_sign_in_and_the_admin_host()
    {
        var admin = await SignedInAdminHostAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostBareAsync("/admin/appearance/preview", new() { ["theme"] = "signature" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostBareAsync("/admin/appearance/preview/stop", new())).StatusCode);

        var signedOut = AdminHost();
        var response = await signedOut.PostBareAsync("/admin/appearance/preview", new() { ["theme"] = "signature" });
        Assert.True(response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, response.StatusCode.ToString());
        if (response.StatusCode == HttpStatusCode.Redirect) Assert.StartsWith("/account/login", AdminSession.Location(response));

        Assert.True((await factory.SendAsync(Www + "/admin/appearance/preview", HttpMethod.Post)).StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest); // nothing is set either way
        Assert.False((await factory.SendAsync(Www + "/admin/appearance/preview", HttpMethod.Post)).Headers.Contains("Set-Cookie"));
        Assert.Equal(HttpStatusCode.NotFound, (await factory.GetAsync(Www + "/admin/appearance")).StatusCode);

        // An unknown theme id starts nothing.
        var doc = await admin.GetDocAsync("/admin/appearance");
        var form = doc.QuerySelectorAll("form").OfType<IHtmlFormElement>().First(f => f.GetAttribute("action") == "/admin/appearance/preview");
        var unknown = await admin.PostFormAsync(form, "/admin/appearance", new() { ["theme"] = "nope" });
        Assert.Equal("/admin/appearance", AdminSession.Location(unknown));
        Assert.False(unknown.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(c => c.StartsWith(ThemePreview.CookieName + "=nope")));
    }

    [Fact]
    public async Task The_launched_sitemap_and_robots_are_the_same_in_both_themes()
    {
        string[] Paths = ["/sitemap.xml", "/robots.txt"];
        var results = new Dictionary<string, string>();
        foreach (var key in new[] { "classic", "signature" })
        {
            await SetPublishedAsync(key);
            foreach (var path in Paths)
            {
                var response = await factory.GetAsync(Www + path);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                var body = await response.BodyAsync();
                if (key == "classic") results[path] = body; else Assert.Equal(results[path], body);
            }
        }
        await SetPublishedAsync("classic");
    }
}
