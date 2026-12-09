using BeautifulDay.Tests;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace BeautifulDay.A11y;

/// <summary>S9 acceptance: the notice bar (and the storm pointer) pass axe at 1280 and 375, reflow at 320 and 200% text, keep the keyboard order, and are photographed into .local/s9-screens.</summary>
public class NoticeAccessibilityTests(Site<NoticeSiteFactory> site) : IClassFixture<Site<NoticeSiteFactory>>
{
    private async Task ShowAsync(string tone, bool link = true, string? text = null)
    {
        await GuideTestHelpers.SetAsync(site.Factory, "hurricane-preparedness", true);
        await site.Factory.SetNoticeAsync(text ?? "Our office is closed Monday for the holiday.", tone: tone, url: link ? "/contact" : "", label: link ? "Contact us" : "");
    }

    private static string OutDir
    {
        get
        {
            var dir = RepoRoot.Combine(".local", "s9-screens");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    private static Task<bool> Overflows(IPage page) => page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth");

    [ChromiumTheory]
    [InlineData("info", "/")]
    [InlineData("info", "/contact")]
    [InlineData("storm", "/")]
    [InlineData("storm", "/contact")]
    public async Task Axe_sweep_has_zero_violations_with_each_tone(string tone, string path)
    {
        await ShowAsync(tone);
        foreach (var width in new[] { 1280, 375 })
        {
            var page = await site.OpenAsync(path, width);
            Assert.Equal(1, await page.Locator("aside[aria-label='Site notice']").CountAsync());
            if (tone == "storm" && path == "/") Assert.Equal(1, await page.Locator(".storm-pointer").CountAsync());
            var results = await page.RunAxe();
            Assert.True(results.Violations.Length == 0, $"{tone} {path} @{width}: " + string.Join("; ", results.Violations.Select(v => $"{v.Id} ({v.Nodes.Length} nodes): {v.Help}")));
        }
    }

    [ChromiumTheory, InlineData("info"), InlineData("storm")]
    public async Task A_long_notice_with_a_link_reflows_at_320_and_at_200_percent_text(string tone)
    {
        await ShowAsync(tone, text: "Heavy rain is expected across the parish through Thursday evening, and several roads near the bayou may close without warning, so please plan any showings for later in the week and check with your agent before you leave.");
        var page = await site.OpenAsync("/", 320, 800);
        Assert.False(await Overflows(page), "horizontal scroll at 320px");
        await page.EvaluateAsync("document.documentElement.style.fontSize = '200%'");
        Assert.False(await Overflows(page), "horizontal scroll at 320px with 200% text");
        var box = await page.Locator("aside[aria-label='Site notice']").BoundingBoxAsync();
        var inner = await page.Locator("aside[aria-label='Site notice'] p").BoundingBoxAsync();
        Assert.True(inner!.Height <= box!.Height, "the notice text is clipped");
    }

    [ChromiumFact]
    public async Task Keyboard_order_is_skip_link_then_the_notice_link_then_the_logo()
    {
        await ShowAsync("info");
        var page = await site.OpenAsync("/");
        await page.Keyboard.PressAsync("Tab");
        Assert.Equal("Skip to main content", (await page.EvaluateAsync<string>("document.activeElement.textContent")).Trim());
        await page.Keyboard.PressAsync("Tab");
        Assert.Equal("Contact us", (await page.EvaluateAsync<string>("document.activeElement.textContent")).Trim());
        await page.Keyboard.PressAsync("Tab");
        Assert.Contains("brand", await page.EvaluateAsync<string>("document.activeElement.className"));
    }

    [ChromiumFact]
    public async Task Print_hides_the_notice()
    {
        await ShowAsync("info");
        var page = await site.OpenAsync("/");
        await page.EmulateMediaAsync(new() { Media = Media.Print });
        Assert.False(await page.Locator("aside[aria-label='Site notice']").IsVisibleAsync(), "the notice is visible in print");
    }

    [ChromiumFact]
    public async Task Evidence_screenshots_of_the_notice_bar_on_home_at_1440_and_390()
    {
        foreach (var tone in new[] { "info", "storm" })
        {
            await ShowAsync(tone);
            foreach (var (w, h) in new[] { (1440, 900), (390, 844) })
            {
                var page = await site.OpenAsync("/", w, h);
                await page.EvaluateAsync("document.fonts.ready");
                Assert.False(await Overflows(page), $"home scrolls horizontally at {w}");
                await page.ScreenshotAsync(new() { Path = Path.Combine(OutDir, $"notice-{tone}-{w}.png"), Clip = new() { X = 0, Y = 0, Width = w, Height = h } });
            }
        }
    }
}
