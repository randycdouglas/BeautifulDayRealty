using BeautifulDay.Tests;
using Microsoft.Playwright;
using SkiaSharp;

namespace BeautifulDay.A11y;

/// <summary>
/// V3 acceptance. Captures fold and full-page screenshots of the home page (and the reference, and key inner pages) into <c>.local/v3-screens/</c>,
/// and asserts: no horizontal scroll, no broken image, no console error or failed request, no foreign origin, hero text contrast over the photograph,
/// focus ring, and 44 px targets. Set BDR_BASE_URL (for example https://localhost:7101) to capture a running site instead of the test server.
/// </summary>
public class V3EvidenceTests(Site<SiteFactory> site) : IClassFixture<Site<SiteFactory>>
{
    private static readonly (int W, int H)[] Sizes = [(1920, 1080), (1440, 900), (768, 1024), (390, 844), (320, 568)];

    private string Base => (Environment.GetEnvironmentVariable("BDR_BASE_URL") ?? site.BaseUrl).TrimEnd('/');

    private static string OutDir
    {
        get
        {
            // The test server has no approved agents, so its captures go to a separate folder and never overwrite the real-portrait evidence.
            var dir = RepoRoot.Combine(".local", string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BDR_BASE_URL")) ? "v3-screens-testserver" : "v3-screens");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    private async Task<IPage> OpenAsync(string url, int w, int h)
    {
        var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = w, Height = h }, IgnoreHTTPSErrors = true, BypassCSP = true /* the contrast measurement injects a style tag to hide the text; the site policy forbids inline style */ });
        var page = await context.NewPageAsync();
        await page.GotoAsync(url, new() { WaitUntil = WaitUntilState.NetworkIdle });
        await page.EvaluateAsync("document.fonts.ready");
        return page;
    }

    private static async Task LoadLazyImagesAsync(IPage page)
    {
        await page.EvaluateAsync("window.scrollTo(0, document.body.scrollHeight)");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.WaitForTimeoutAsync(400);
        await page.EvaluateAsync("window.scrollTo(0, 0)");
    }

    [ChromiumFact]
    public async Task Home_evidence_screenshots_and_page_health_at_five_widths()
    {
        var problems = new List<string>();
        foreach (var (w, h) in Sizes)
        {
            var errors = new List<string>();
            var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = w, Height = h }, IgnoreHTTPSErrors = true });
            var page = await context.NewPageAsync();
            page.Console += (_, m) => { if (m.Type == "error") errors.Add("console: " + m.Text); };
            page.PageError += (_, e) => errors.Add("pageerror: " + e);
            page.RequestFailed += (_, r) => errors.Add("failed: " + r.Url);
            page.Request += (_, r) => { if (!r.Url.StartsWith(Base) && !r.Url.StartsWith("data:")) errors.Add("foreign origin: " + r.Url); };
            await page.GotoAsync(Base + "/", new() { WaitUntil = WaitUntilState.NetworkIdle });
            await page.EvaluateAsync("document.fonts.ready");
            await LoadLazyImagesAsync(page);

            if (await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth")) problems.Add($"{w}: horizontal scroll");
            var broken = await page.EvaluateAsync<string[]>("[...document.images].filter(i => !(i.complete && i.naturalWidth > 0)).map(i => i.currentSrc || i.src)");
            if (broken.Length > 0) problems.Add($"{w}: broken images {string.Join(",", broken)}");
            problems.AddRange(errors.Select(e => $"{w}: {e}"));

            await page.ScreenshotAsync(new() { Path = Path.Combine(OutDir, $"home-{w}-fold.png") });
            await page.ScreenshotAsync(new() { Path = Path.Combine(OutDir, $"home-{w}-full.png"), FullPage = true });
            if (w == 390)
            {
                await page.Locator("summary").ClickAsync();
                await page.ScreenshotAsync(new() { Path = Path.Combine(OutDir, "home-390-menu-open.png") });
            }
            await context.CloseAsync();
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [ChromiumFact]
    public async Task Reference_and_inner_page_screenshots()
    {
        var reference = new Uri(RepoRoot.Combine("docs", "BDR-v3", "home.html")).AbsoluteUri;
        foreach (var (w, h) in Sizes)
        {
            var page = await OpenAsync(reference, w, h);
            await page.ScreenshotAsync(new() { Path = Path.Combine(OutDir, $"ref-{w}-fold.png") });
            await page.ScreenshotAsync(new() { Path = Path.Combine(OutDir, $"ref-{w}-full.png"), FullPage = true });
            await page.Context.CloseAsync();
        }
        foreach (var (w, h) in new[] { (1440, 900), (390, 844) })
        {
            foreach (var path in new[] { "/buy", "/sell", "/contact", "/our-team", "/our-team/karly-rodrigue", "/communities", "/communities/houma", "/does-not-exist" })
            {
                var page = await OpenAsync(Base + path, w, h);
                await LoadLazyImagesAsync(page);
                Assert.False(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth"), $"{path} @{w}: horizontal scroll");
                await page.ScreenshotAsync(new() { Path = Path.Combine(OutDir, $"page-{(path.Trim('/').Replace('/', '-') is { Length: > 0 } s ? s : "home")}-{w}-full.png"), FullPage = true });
                await page.Context.CloseAsync();
            }
        }
    }

    private static double Luminance(SKColor c)
    {
        static double L(byte v) { var s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * L(c.Red) + 0.7152 * L(c.Green) + 0.0722 * L(c.Blue);
    }

    /// <summary>C11: white (or the dark-surface eyebrow color) over the lightest 1 % of the photograph behind each text box.</summary>
    [ChromiumFact]
    public async Task Hero_text_has_enough_contrast_over_the_photograph()
    {
        var failures = new List<string>();
        var report = new List<string>();
        foreach (var (w, h) in Sizes)
        {
            var page = await OpenAsync(Base + "/", w, h);
            var boxes = await page.EvaluateAsync<double[][]>(@"() => [...document.querySelectorAll('.hero--home .eyebrow, .hero--home h1 .hero__line, .hero--home .hero__lede, .hero--home .actions .button--secondary')].map(e => { const g = document.createRange(); g.selectNodeContents(e); const r = g.getBoundingClientRect(); return [r.x, r.y, r.width, r.height, e.matches('.eyebrow') ? 1 : e.closest('h1') ? 2 : 0]; })");
            await page.AddStyleTagAsync(new() { Content = ".hero__text{visibility:hidden}" });
            var png = await page.ScreenshotAsync();
            using var bitmap = SKBitmap.Decode(png);
            foreach (var b in boxes)
            {
                var x0 = Math.Max(0, (int)b[0]); var y0 = Math.Max(0, (int)b[1]);
                var x1 = Math.Min(bitmap.Width, (int)(b[0] + b[2])); var y1 = Math.Min(bitmap.Height, (int)(b[1] + b[3]));
                var lums = new List<double>();
                for (var y = y0; y < y1; y += 2) for (var x = x0; x < x1; x += 2) lums.Add(Luminance(bitmap.GetPixel(x, y)));
                if (lums.Count == 0) continue;
                lums.Sort();
                var bright = lums[Math.Min(lums.Count - 1, (int)(lums.Count * 0.99))];
                var fg = b[4] == 1 ? Luminance(new SKColor(0xdf, 0xcb, 0xb2)) : 1.0;
                var ratio = (fg + 0.05) / (bright + 0.05);
                var needed = b[4] == 2 ? 3.0 : 4.5;
                report.Add($"{w}: box {(int)b[0]},{(int)b[1]} kind {b[4]} ratio {ratio:0.00} needs {needed}");
                if (ratio < needed) failures.Add($"{w}px: text at {(int)b[0]},{(int)b[1]} ({(int)b[2]}x{(int)b[3]}) contrast {ratio:0.00} < {needed}");
            }
            await page.Context.CloseAsync();
        }
        File.WriteAllLines(Path.Combine(OutDir, "hero-contrast.txt"), report);
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [ChromiumFact]
    public async Task Focus_ring_is_three_pixels_and_targets_are_44px_tall_on_a_phone()
    {
        var page = await OpenAsync(Base + "/", 390, 844);
        await page.Locator("summary").ClickAsync();
        var small = await page.EvaluateAsync<string[]>(@"() => [...document.querySelectorAll('header a, header summary, .hero a, .tile a, .closing-band a, footer a')]
            .filter(e => e.getClientRects().length > 0 && e.getBoundingClientRect().height < 43.5).map(e => e.textContent.trim() + ' ' + Math.round(e.getBoundingClientRect().height))");
        Assert.True(small.Length == 0, "targets under 44px: " + string.Join("; ", small));
        foreach (var selector in new[] { ".hero--home .button", ".tile__link", "footer a" })
        {
            var el = page.Locator(selector).First;
            await el.FocusAsync();
            await page.Keyboard.PressAsync("Shift+Tab");
            await page.Keyboard.PressAsync("Tab");
            Assert.Equal("3px", await el.EvaluateAsync<string>("e => getComputedStyle(e).outlineWidth"));
        }
        await page.Context.CloseAsync();
    }
}
