using BeautifulDay.Tests;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace BeautifulDay.A11y;

/// <summary>S7 acceptance: with three guides forced public in the test host, the index and a guide pass axe at 1280 and 375, reflow at 320 and 200% text, print correctly, and are photographed into .local/s7-screens.</summary>
public class GuideAccessibilityTests(Site<SiteFactory> site) : IClassFixture<Site<SiteFactory>>
{
    private const string Guide = "/guides/flood-zones-insurance";

    private async Task PublishAsync()
    {
        foreach (var slug in new[] { "flood-zones-insurance", "hurricane-preparedness", "waterfront-living" }) await GuideTestHelpers.SetAsync(site.Factory, slug, true);
    }

    private static string OutDir
    {
        get
        {
            var dir = RepoRoot.Combine(".local", "s7-screens");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    private static async Task AssertNoViolationsAsync(IPage page, string label)
    {
        var results = await page.RunAxe();
        Assert.True(results.Violations.Length == 0, $"{label}: " + string.Join("; ", results.Violations.Select(v => $"{v.Id} ({v.Nodes.Length} nodes): {v.Help}")));
    }

    private static Task<bool> Overflows(IPage page) => page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth");

    [ChromiumTheory, InlineData("/guides"), InlineData(Guide), InlineData("/")]
    public async Task Axe_sweep_has_zero_violations_and_the_page_reflows(string path)
    {
        await PublishAsync();
        foreach (var width in new[] { 1280, 375 })
        {
            var page = await site.OpenAsync(path, width);
            await AssertNoViolationsAsync(page, $"{path} @{width}");
        }
        var narrow = await site.OpenAsync(path, 320, 800);
        Assert.False(await Overflows(narrow), "horizontal scroll at 320px");
        await narrow.EvaluateAsync("document.documentElement.style.fontSize = '200%'");
        Assert.False(await Overflows(narrow), "horizontal scroll at 320px with 200% text");
    }

    [ChromiumFact]
    public async Task Print_hides_the_navigation_related_list_and_closing_band_and_shows_the_source_addresses()
    {
        await PublishAsync();
        var page = await site.OpenAsync(Guide);
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        Assert.False(await page.Locator("header .site-nav").First.IsVisibleAsync(), "site navigation is visible in print");
        Assert.False(await page.Locator("section.guide__related").IsVisibleAsync(), "related guides are visible in print");
        Assert.False(await page.Locator(".closing-band").IsVisibleAsync(), "closing band is visible in print");
        Assert.False(await page.Locator("nav.breadcrumbs").IsVisibleAsync(), "breadcrumbs are visible in print");
        Assert.True(await page.Locator("p.guide__notice").IsVisibleAsync(), "the notice is hidden in print");
        var after = await page.Locator(".guide__sources a").First.EvaluateAsync<string>("e => getComputedStyle(e, '::after').content");
        Assert.Contains("https://", after);
    }

    [ChromiumFact]
    public async Task Evidence_screenshots_of_the_index_and_a_guide_at_1440_and_390()
    {
        await PublishAsync();
        foreach (var (w, h) in new[] { (1440, 900), (390, 844) })
        {
            foreach (var (path, name) in new[] { ("/guides", "guides"), (Guide, "guide"), ("/", "home") })
            {
                var page = await site.OpenAsync(path, w, h);
                await page.EvaluateAsync("document.fonts.ready");
                Assert.False(await Overflows(page), $"{path} scrolls horizontally at {w}");
                await page.ScreenshotAsync(new() { Path = Path.Combine(OutDir, $"{name}-{w}-full.png"), FullPage = true });
            }
        }
    }
}
