using BeautifulDay.Tests;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace BeautifulDay.A11y;

/// <summary>
/// S6 acceptance: the four inquiry forms (and their error state) have zero axe violations at 1280 and 375, can be used by keyboard alone
/// with the honeypot skipped, and reflow at 320 px and 200 % text with errors showing. The pages ship no script; the forms post like any page.
/// </summary>
public class LeadFormAccessibilityTests(Site<SiteFactory> site) : IClassFixture<Site<SiteFactory>>
{
    public static TheoryData<string> FormRoutes => new() { "/contact", "/home-valuation", "/showing", "/relocation-guide" };

    /// <summary>Opens the form, waits out the 3-second spam rule like a person would, and submits it empty.</summary>
    private async Task<IPage> SubmitEmptyAsync(string path, int width, int height = 900)
    {
        var page = await site.OpenAsync(path, width, height);
        await page.WaitForTimeoutAsync(3300);
        await page.Locator("#lead-form button[type=submit]").ClickAsync();
        await page.WaitForSelectorAsync(".lead-form .error-summary");
        return page;
    }

    private static async Task AssertNoViolationsAsync(IPage page, string label)
    {
        var results = await page.RunAxe();
        Assert.True(results.Violations.Length == 0,
            $"{label}: " + string.Join("; ", results.Violations.Select(v => $"{v.Id} ({v.Nodes.Length} nodes): {v.Help}")));
    }

    private static Task<bool> Overflows(IPage page) =>
        page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth");

    [ChromiumTheory, MemberData(nameof(FormRoutes))]
    public async Task Error_state_has_zero_violations_links_to_each_field_and_the_page_title_starts_with_Error(string path)
    {
        foreach (var width in new[] { 1280, 375 })
        {
            var page = await SubmitEmptyAsync(path, width);
            await AssertNoViolationsAsync(page, $"{path} with errors @{width}");
            Assert.StartsWith("Error: ", await page.TitleAsync());
            Assert.Equal("alert", await page.Locator(".lead-form .error-summary").GetAttributeAsync("role"));
            var links = await page.Locator(".lead-form .error-summary a").EvaluateAllAsync<string[]>("els => els.map(e => e.getAttribute('href'))");
            Assert.NotEmpty(links);
            foreach (var href in links)
            {
                var id = href[(href.IndexOf('#') + 1)..];
                Assert.Equal(path, href[..href.IndexOf('#')]);
                Assert.Equal("true", await page.Locator("#" + id).GetAttributeAsync("aria-invalid"));
                Assert.NotEmpty(await page.Locator($"#{id}-error").InnerTextAsync());
            }
            await page.Locator(".lead-form .error-summary a").First.ClickAsync();
            Assert.EndsWith("#" + links[0][(links[0].IndexOf('#') + 1)..], page.Url);
            await page.ScreenshotAsync(new() { Path = DefaultSiteTests.Shot($"lead{path.Replace('/', '-')}-errors-{width}.png"), FullPage = true });
        }
    }

    [ChromiumTheory, MemberData(nameof(FormRoutes))]
    public async Task Tab_reaches_every_control_in_visual_order_and_skips_the_honeypot(string path)
    {
        var page = await site.OpenAsync(path, 1280);
        var expected = await page.EvaluateAsync<string[]>(@"() => {
            const seen = new Set();
            return [...document.querySelectorAll('#lead-form input:not([type=hidden]), #lead-form select, #lead-form textarea, #lead-form button, #lead-form .form-consent a')]
                .filter(e => e.tabIndex >= 0 && !e.closest('.hp'))
                .filter(e => { if (e.type !== 'radio') return true; if (seen.has(e.name)) return false; seen.add(e.name); return true; })
                .map(e => e.id || e.name || e.tagName.toLowerCase()); }");
        Assert.True(expected.Length >= 5);

        await page.Locator("#Name").FocusAsync();
        var trail = new List<string>();
        for (var i = 0; i < expected.Length; i++)
        {
            trail.Add(await page.EvaluateAsync<string>("() => { const e = document.activeElement; return e.id || e.name || e.tagName.toLowerCase(); }"));
            if (i < expected.Length - 1) await page.Keyboard.PressAsync("Tab");
        }
        Assert.Equal(expected, trail);
        Assert.DoesNotContain("reference_code", trail);

        // Focus is visible on a control.
        await page.Locator("#Name").FocusAsync();
        Assert.Equal("3px", await page.Locator("#Name").EvaluateAsync<string>("e => getComputedStyle(e).outlineWidth"));
    }

    [ChromiumFact]
    public async Task Contact_form_with_errors_reflows_at_320px_and_at_200_percent_text()
    {
        var page = await SubmitEmptyAsync("/contact", 320, 800);
        Assert.False(await Overflows(page), "horizontal scroll at 320px");
        await page.EvaluateAsync("document.documentElement.style.fontSize = '200%'");
        Assert.False(await Overflows(page), "horizontal scroll at 320px with 200% text");
        await page.SetViewportSizeAsync(1280, 900);
        Assert.False(await Overflows(page), "horizontal scroll at 1280px with 200% text");
        await page.ScreenshotAsync(new() { Path = DefaultSiteTests.Shot("lead-contact-errors-text200-1280.png"), FullPage = true });
    }

    [ChromiumFact]
    public async Task The_honeypot_is_off_screen_and_nothing_is_requested_from_another_origin()
    {
        var page = await site.OpenAsync("/contact", 1280);
        var box = await page.Locator(".hp").BoundingBoxAsync();
        Assert.True(box is null || box.X < -5000 || box.X + box.Width < 0, "honeypot is on screen");
        var foreign = new List<string>();
        page.Request += (_, r) => { if (!r.Url.StartsWith(site.BaseUrl) && !r.Url.StartsWith("data:")) foreign.Add(r.Url); };
        await page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });
        Assert.Empty(foreign);
        Assert.Equal(0, await page.Locator("script:not([type='application/ld+json'])").CountAsync());
    }
}
