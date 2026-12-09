using BeautifulDay.Tests;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace BeautifulDay.A11y;

public class DefaultSiteTests(Site<SiteFactory> site) : IClassFixture<Site<SiteFactory>>
{
    public static TheoryData<string> PublicRoutes => new()
    {
        "/", "/does-not-exist", "/buy", "/sell", "/relocate", "/rentals", "/contact", "/home-valuation", "/showing", "/relocation-guide", "/thanks/contact", "/privacy", "/accessibility", "/communities", "/communities/houma",
    };

    /// <summary>S2 acceptance: the 320 px and 200% text checks are repeated on these routes.</summary>
    public static TheoryData<string> ReflowRoutes => new() { "/", "/does-not-exist", "/sell", "/contact", "/communities", "/communities/houma" };

    private static async Task AssertNoViolationsAsync(IPage page, string label)
    {
        var results = await page.RunAxe();
        Assert.True(results.Violations.Length == 0,
            $"{label}: " + string.Join("; ", results.Violations.Select(v => $"{v.Id} ({v.Nodes.Length} nodes): {v.Help}")));
    }

    [ChromiumTheory, MemberData(nameof(PublicRoutes))]
    public async Task Axe_sweep_has_zero_violations(string path)
    {
        foreach (var width in new[] { 1280, 375 })
        {
            var page = await site.OpenAsync(path, width);
            await AssertNoViolationsAsync(page, $"{path} @{width}");
        }
    }

    [ChromiumTheory, MemberData(nameof(ReflowRoutes))]
    public async Task No_horizontal_scroll_at_320px_and_at_200_percent_text(string path)
    {
        var page = await site.OpenAsync(path, 320, 800);
        Assert.False(await Overflows(page), "horizontal scroll at 320px");
        await page.EvaluateAsync("document.documentElement.style.fontSize = '200%'");
        Assert.False(await Overflows(page), "horizontal scroll at 320px with 200% text");
        await page.SetViewportSizeAsync(1280, 900);
        Assert.False(await Overflows(page), "horizontal scroll at 1280px with 200% text");
        await page.ScreenshotAsync(new() { Path = Shot($"{Slug(path)}-text200-1280.png"), FullPage = true });
    }

    [ChromiumFact]
    public async Task Skip_link_is_first_stop_visible_and_moves_focus_to_main()
    {
        var page = await site.OpenAsync("/");
        await page.Keyboard.PressAsync("Tab");
        var skip = page.Locator("a.skip-link");
        Assert.True(await skip.EvaluateAsync<bool>("e => e === document.activeElement"));
        var box = await skip.BoundingBoxAsync();
        Assert.NotNull(box);
        Assert.True(box!.Y >= 0 && box.X >= 0 && box.Width > 40 && box.Height > 20, "skip link is not visible when focused");
        Assert.Equal("3px", await skip.EvaluateAsync<string>("e => getComputedStyle(e).outlineWidth"));
        await page.ScreenshotAsync(new() { Path = Shot("skip-link-focused.png") });
        await page.Keyboard.PressAsync("Enter");
        Assert.Equal("main", await page.EvaluateAsync<string>("document.activeElement.id"));
    }

    [ChromiumFact]
    public async Task Logo_has_no_visible_box_edge_on_the_black_header()
    {
        foreach (var width in new[] { 1280, 375 })
        {
            var page = await site.OpenAsync("/", width);
            Assert.Equal("rgb(0, 0, 0)", await page.Locator("header.site-header").EvaluateAsync<string>("e => getComputedStyle(e).backgroundColor"));
            // Brightest channel found on the outer ring of the decoded image (0 = pure black).
            var edge = await page.Locator("header img.brand-logo").EvaluateAsync<int>(@"img => {
                const c = document.createElement('canvas'); c.width = img.naturalWidth; c.height = img.naturalHeight;
                const x = c.getContext('2d'); x.drawImage(img, 0, 0);
                let max = 0;
                const ring = 6;
                const px = (sx, sy, w, h) => { const d = x.getImageData(sx, sy, w, h).data; for (let i = 0; i < d.length; i += 4) max = Math.max(max, d[i], d[i+1], d[i+2], 255 - d[i+3] === 255 ? 0 : 0); };
                px(0, 0, c.width, ring); px(0, c.height - ring, c.width, ring); px(0, 0, ring, c.height); px(c.width - ring, 0, ring, c.height);
                return max; }");
            Assert.True(edge <= 3, $"logo edge ring has channel value {edge} at {width}px");
            await page.Locator("header").ScreenshotAsync(new() { Path = Shot($"header-{width}.png") });
        }
    }

    [ChromiumFact]
    public async Task Nothing_is_requested_from_another_origin()
    {
        var page = await site.OpenAsync("/", 1280);
        var foreign = new List<string>();
        page.Request += (_, r) => { if (!r.Url.StartsWith(site.BaseUrl) && !r.Url.StartsWith("data:")) foreign.Add(r.Url); };
        await page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });
        Assert.Empty(foreign);
    }

    [ChromiumFact]
    public async Task Fonts_render_as_cormorant_garamond_and_dm_sans()
    {
        var page = await site.OpenAsync("/");
        await page.EvaluateAsync("document.fonts.ready");
        var heading = await page.EvaluateAsync<bool>("document.fonts.check('500 32px \"Cormorant Garamond\"')");
        var body = await page.EvaluateAsync<bool>("document.fonts.check('400 18px \"DM Sans\"')");
        Assert.True(heading && body);
        await page.ScreenshotAsync(new() { Path = Shot("home-1280.png"), FullPage = true });
        await page.SetViewportSizeAsync(375, 800);
        await page.ScreenshotAsync(new() { Path = Shot("home-375.png"), FullPage = true });
    }

    private static Task<bool> Overflows(IPage page) =>
        page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth");

    private static string Slug(string path) => path == "/" ? "home" : path.Trim('/').Replace('/', '-');

    internal static string Shot(string name)
    {
        var dir = Path.Combine(Path.GetTempPath(), "bdr-s2-shots");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, name);
    }
}

public class NavigationMenuTests(Site<AllLiveSiteFactory> site) : IClassFixture<Site<AllLiveSiteFactory>>
{
    [ChromiumFact]
    public async Task Axe_sweep_with_navigation_present_has_zero_violations()
    {
        foreach (var width in new[] { 1280, 375 })
        {
            var page = await site.OpenAsync("/", width);
            var results = await page.RunAxe();
            Assert.True(results.Violations.Length == 0, $"@{width}: " + string.Join("; ", results.Violations.Select(v => $"{v.Id}: {v.Help}")));
            if (width == 375)
            {
                await page.Locator("summary").ClickAsync();
                await Settle.AnimationsAsync(page); // the menu button fades its colors for 0.2 s after a click; measure once settled
                results = await page.RunAxe();
                Assert.True(results.Violations.Length == 0, "menu open @375: " + string.Join("; ", results.Violations.Select(v => $"{v.Id}: {v.Help}")));
            }
        }
    }

    [ChromiumFact]
    public async Task Desktop_shows_inline_links_without_a_menu_button()
    {
        var page = await site.OpenAsync("/", 1280);
        Assert.False(await page.Locator("header summary").IsVisibleAsync());
        Assert.True(await page.Locator("header .site-nav__desktop .site-nav__link", new() { HasText = "Communities" }).IsVisibleAsync());
        var tablet = await site.OpenAsync("/", 768, 1024);
        Assert.False(await tablet.Locator("header summary").IsVisibleAsync());
        Assert.True(await tablet.Locator("header .site-nav__desktop").IsVisibleAsync());
        await page.Locator("header").ScreenshotAsync(new() { Path = DefaultSiteTests.Shot("nav-1280.png") });
    }

    [ChromiumFact]
    public async Task Mobile_menu_opens_and_closes_with_the_keyboard()
    {
        var page = await site.OpenAsync("/", 375);
        Assert.False(await page.Locator("header .site-nav__panel .site-nav__link").First.IsVisibleAsync());
        await page.Keyboard.PressAsync("Tab"); // skip link
        await page.Keyboard.PressAsync("Tab"); // home link
        await page.Keyboard.PressAsync("Tab"); // menu summary
        Assert.True(await page.Locator("summary").EvaluateAsync<bool>("e => e === document.activeElement"));
        await page.Keyboard.PressAsync("Enter");
        Assert.True(await page.Locator("details.site-nav-menu").EvaluateAsync<bool>("e => e.open"));
        Assert.True(await page.Locator("header .site-nav__panel .site-nav__link").First.IsVisibleAsync());
        await page.ScreenshotAsync(new() { Path = DefaultSiteTests.Shot("menu-open-375.png") });
        await page.Keyboard.PressAsync("Tab");
        Assert.True(await page.Locator("header .site-nav__panel .site-nav__link").First.EvaluateAsync<bool>("e => e === document.activeElement"));
        Assert.Equal("3px", await page.Locator("header .site-nav__panel .site-nav__link").First.EvaluateAsync<string>("e => getComputedStyle(e).outlineWidth"));
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.PressAsync("Space");
        Assert.False(await page.Locator("details.site-nav-menu").EvaluateAsync<bool>("e => e.open"));
    }

    [ChromiumFact]
    public async Task Mobile_menu_works_with_scripting_disabled()
    {
        var page = await site.OpenAsync("/", 375, javaScript: false);
        await page.Locator("summary").ClickAsync();
        Assert.True(await page.Locator("header .site-nav__panel .site-nav__link").First.IsVisibleAsync());
        await page.Locator("summary").ClickAsync();
        Assert.False(await page.Locator("header .site-nav__panel .site-nav__link").First.IsVisibleAsync());
    }
}

public class DraftPreviewTests(Site<DraftsSiteFactory> site) : IClassFixture<Site<DraftsSiteFactory>>
{
    [ChromiumFact]
    public async Task Home_with_draft_sections_has_zero_violations()
    {
        foreach (var width in new[] { 1280, 375 })
        {
            var page = await site.OpenAsync("/", width);
            var results = await page.RunAxe();
            Assert.True(results.Violations.Length == 0, $"@{width}: " + string.Join("; ", results.Violations.Select(v => $"{v.Id}: {v.Help}")));
            await page.ScreenshotAsync(new() { Path = DefaultSiteTests.Shot($"home-drafts-{width}.png"), FullPage = true });
        }
    }
}

public sealed class ChromiumTheoryAttribute : TheoryAttribute
{
    public ChromiumTheoryAttribute()
    {
        if (!ChromiumFactAttribute.ChromiumInstalled())
        {
            Skip = "Playwright Chromium is not installed. Run: pwsh tests/BeautifulDay.A11y/bin/Debug/net10.0/playwright.ps1 install chromium";
        }
    }
}
