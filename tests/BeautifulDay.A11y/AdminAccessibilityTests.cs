using BeautifulDay.Tests;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace BeautifulDay.A11y;

/// <summary>
/// S3 acceptance: admin pages work with scripting disabled and at phone width, with zero axe violations. The site ships no script,
/// so the markup is the same either way; axe itself needs scripting, so it runs in a normal context, and the no-script flows below
/// run in a context with JavaScript off and use only locators.
/// </summary>
public class AdminAccessibilityTests(Site<SiteFactory> site) : IClassFixture<Site<SiteFactory>>
{
    private static readonly string[] Routes =
    [
        "/admin", "/admin/settings", "/admin/search-area", "/admin/rentals-search", "/admin/pages", "/admin/pages/buy", "/admin/content", "/admin/content/home",
        "/admin/faqs", "/admin/faqs/new", "/admin/media", "/admin/team", "/admin/communities", "/admin/communities/houma", "/admin/guides", "/admin/guides/jobs", "/admin/guides/jobs/preview", "/account/password", "/admin/leads", "/admin/leads/mail", "/admin/notice",
    ];

    /// <summary>One inquiry for the detail and delete pages (a throwaway value in a throwaway database).</summary>
    private async Task<int> EnsureLeadAsync()
    {
        var factory = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Microsoft.EntityFrameworkCore.IDbContextFactory<BeautifulDay.Web.Data.SiteDbContext>>(site.Factory.Services);
        await using var db = await factory.CreateDbContextAsync();
        var existing = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstOrDefaultAsync(db.Leads);
        if (existing is not null) return existing.Id;
        var lead = new BeautifulDay.Web.Data.Lead
        {
            SubmissionId = Guid.NewGuid(), Kind = BeautifulDay.Web.Data.LeadKind.Showing, Name = "Pat Example", Email = "pat@example.test", Phone = "985 555 0100",
            Message = "Test inquiry.", Extra = "{\"PropertyAddress\":\"1 Example Way\",\"PreferredTime\":\"Saturday morning\"}", SourcePath = "/showing",
        };
        db.Leads.Add(lead);
        await db.SaveChangesAsync();
        return lead.Id;
    }

    private async Task<IPage> SignedInAsync(int width, bool javaScript)
    {
        var page = await site.OpenAsync("/account/login", width, javaScript: javaScript);
        await page.Locator("#Email").FillAsync(SiteFactory.AdminEmail);
        await page.Locator("#Password").FillAsync(SiteFactory.AdminPassword);
        await page.Locator("main button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(site.BaseUrl + "/admin");
        return page;
    }

    private async Task UploadAsync(IPage page, string alt, int width = 1200, int height = 800)
    {
        await page.GotoAsync(site.BaseUrl + "/admin/media");
        await page.Locator("#File").SetInputFilesAsync(new FilePayload { Name = "a.jpg", MimeType = "image/jpeg", Buffer = TestImages.Make(width, height) });
        await page.Locator("#Alt").FillAsync(alt);
        await page.Locator("#Source").SelectOptionAsync("OwnerSupplied");
        await page.Locator("main button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(site.BaseUrl + "/admin/media?saved=1");
    }

    private static async Task AssertCleanAsync(IPage page, string label)
    {
        var results = await page.RunAxe();
        Assert.True(results.Violations.Length == 0, $"{label}: " + string.Join("; ", results.Violations.Select(v => $"{v.Id} ({v.Nodes.Length} nodes): {v.Help}")));
        Assert.False(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth"), $"{label}: horizontal scroll");
    }

    [ChromiumFact]
    public async Task The_sign_in_page_has_zero_violations_at_desktop_and_phone_width()
    {
        foreach (var width in new[] { 1280, 375 })
        {
            var page = await site.OpenAsync("/account/login", width);
            await AssertCleanAsync(page, $"/account/login @{width}");
            await page.ScreenshotAsync(new() { Path = DefaultSiteTests.Shot($"admin-login-{width}.png"), FullPage = true });
        }
    }

    [ChromiumTheory]
    [InlineData(1280)]
    [InlineData(375)]
    public async Task Every_admin_page_has_zero_violations_and_no_horizontal_scroll(int width)
    {
        var page = await SignedInAsync(width, javaScript: true);
        await UploadAsync(page, $"A bright front porch in the afternoon, test at {width}.");
        var leadId = await EnsureLeadAsync();

        foreach (var route in Routes)
        {
            await page.GotoAsync(site.BaseUrl + route);
            await AssertCleanAsync(page, $"{route} @{width}");
            if (route is "/admin" or "/admin/settings" or "/admin/media") await page.ScreenshotAsync(new() { Path = DefaultSiteTests.Shot($"admin{route.Replace('/', '-')}-{width}.png"), FullPage = true });
        }
        foreach (var route in new[] { "/admin/faqs/1", "/admin/faqs/1/delete", "/admin/media/1", "/admin/media/1/delete", "/admin/team/1", "/admin/team/1/approve", "/admin/team/1/hide", $"/admin/leads/{leadId}", $"/admin/leads/{leadId}/delete" })
        {
            var response = await page.GotoAsync(site.BaseUrl + route);
            Assert.Equal(200, response!.Status);
            await AssertCleanAsync(page, $"{route} @{width}");
        }
    }

    [ChromiumFact]
    public async Task Error_states_have_zero_violations_and_link_to_the_field()
    {
        var page = await SignedInAsync(375, javaScript: true);

        await page.GotoAsync(site.BaseUrl + "/admin/settings");
        await page.Locator("#SearchBaseUrl").FillAsync("http://not-https.example.com/path");
        await page.Locator("main button[type=submit]").ClickAsync();
        await page.WaitForSelectorAsync(".error-summary");
        await AssertCleanAsync(page, "settings with an error");
        Assert.Equal("true", await page.Locator("#SearchBaseUrl").GetAttributeAsync("aria-invalid"));
        await page.ScreenshotAsync(new() { Path = DefaultSiteTests.Shot("admin-settings-error-375.png"), FullPage = true });

        await page.Locator(".error-summary a").First.ClickAsync();
        Assert.EndsWith("#SearchBaseUrl", page.Url);

        await page.GotoAsync(site.BaseUrl + "/admin/media");
        await page.Locator("main button[type=submit]").ClickAsync();
        await page.WaitForSelectorAsync(".error-summary");
        await AssertCleanAsync(page, "media upload with errors");
    }

    [ChromiumFact]
    public async Task Sign_in_edit_upload_and_sign_out_work_with_scripting_disabled_at_phone_width()
    {
        var page = await SignedInAsync(375, javaScript: false);

        // A good save.
        await page.GotoAsync(site.BaseUrl + "/admin/settings");
        await page.Locator("#Tagline").FillAsync("Every beautiful day begins with home.");
        await page.Locator("main button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(site.BaseUrl + "/admin/settings?saved=1");
        Assert.NotNull(await page.QuerySelectorAsync("[role=status]"));

        // A refused save shows the summary and keeps the typed value.
        await page.Locator("#SearchBaseUrl").FillAsync("http://nope.example.com");
        await page.Locator("main button[type=submit]").ClickAsync();
        await page.WaitForSelectorAsync(".error-summary");
        Assert.Equal("http://nope.example.com", await page.Locator("#SearchBaseUrl").InputValueAsync());

        // An upload, then using it as a hero photograph.
        await UploadAsync(page, "A shaded lot under live oaks.");
        await page.GotoAsync(site.BaseUrl + "/admin/pages/rentals");
        var value = await page.Locator("#HeroMediaId option:not([value=''])").Last.GetAttributeAsync("value");
        await page.Locator("#HeroMediaId").SelectOptionAsync(value!);
        await page.Locator("main button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(site.BaseUrl + "/admin/pages/rentals?saved=1");

        // A headline edit shows on the public page.
        await page.GotoAsync(site.BaseUrl + "/admin/content/rentals");
        await page.Locator("[id='rentals.1.headline']").FillAsync("A headline typed with scripting off");
        await page.Locator("main button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(site.BaseUrl + "/admin/content/rentals?saved=1");
        await page.GotoAsync(site.BaseUrl + "/rentals");
        Assert.Equal("A headline typed with scripting off", (await page.Locator("h1").InnerTextAsync()).Trim());
        Assert.Equal(1, await page.Locator("img.hero-image").CountAsync());

        // Sign out ends the session.
        await page.GotoAsync(site.BaseUrl + "/admin");
        await page.Locator("form[action='/account/logout'] button").ClickAsync();
        await page.WaitForURLAsync(site.BaseUrl + "/account/login");
        await page.GotoAsync(site.BaseUrl + "/admin");
        Assert.Contains("/account/login", page.Url);
    }

    [ChromiumFact]
    public async Task The_admin_navigation_is_reachable_by_keyboard_and_marks_the_current_page()
    {
        var page = await SignedInAsync(1280, javaScript: true);
        await page.GotoAsync(site.BaseUrl + "/admin/settings");
        Assert.Equal("page", await page.Locator("nav[aria-label=Admin] a[href='/admin/settings']").GetAttributeAsync("aria-current"));
        await page.Keyboard.PressAsync("Tab"); // skip link
        Assert.True(await page.Locator("a.skip-link").EvaluateAsync<bool>("e => e === document.activeElement"));
        await page.Keyboard.PressAsync("Enter");
        await page.WaitForFunctionAsync("document.activeElement && document.activeElement.id === 'main'");
        await page.Locator("nav[aria-label=Admin] a").First.FocusAsync();
        Assert.Equal("3px", await page.Locator("nav[aria-label=Admin] a").First.EvaluateAsync<string>("e => getComputedStyle(e).outlineWidth"));
    }

    [ChromiumFact]
    public async Task A_photograph_with_a_hero_gives_a_split_public_page_that_is_still_clean()
    {
        var page = await SignedInAsync(1280, javaScript: true);
        await UploadAsync(page, "A shaded bayou-side lot with live oaks.", 2400, 1600);

        await page.GotoAsync(site.BaseUrl + "/admin/pages/relocate");
        var value = await page.Locator("#HeroMediaId option:not([value=''])").Last.GetAttributeAsync("value");
        await page.Locator("#HeroMediaId").SelectOptionAsync(value!);
        await page.Locator("main button[type=submit]").ClickAsync();
        await page.WaitForURLAsync(site.BaseUrl + "/admin/pages/relocate?saved=1");

        foreach (var width in new[] { 1280, 375 })
        {
            var pub = await site.OpenAsync("/relocate", width);
            await AssertCleanAsync(pub, $"/relocate with a hero @{width}");
            Assert.True(await pub.Locator("img.hero-image").EvaluateAsync<bool>("i => i.complete && i.naturalWidth > 0"), "hero image did not load");
            await pub.ScreenshotAsync(new() { Path = DefaultSiteTests.Shot($"relocate-hero-{width}.png"), FullPage = true });
        }
    }
}
