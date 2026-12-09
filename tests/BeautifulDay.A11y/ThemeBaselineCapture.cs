using BeautifulDay.Tests;
using Microsoft.Playwright;
using SkiaSharp;

namespace BeautifulDay.A11y;

/// <summary>
/// S12 evidence. Three modes, all silent unless asked, so the normal suite is unaffected:
/// <list type="bullet">
/// <item>BDR_CAPTURE_URL + BDR_CAPTURE_NAME: screenshots of an already running site (for example https://www.beautifuldayrealty.com).</item>
/// <item>BDR_CAPTURE_LOCAL (classic or signature) + BDR_CAPTURE_NAME: the same routes from the test server with everything published, using that theme.</item>
/// <item>BDR_COMPARE_A + BDR_COMPARE_B (folder names): pixel comparison of two capture folders, written to <c>.local/theme-screens/compare-A-vs-B.txt</c>.</item>
/// </list>
/// Captures are full-page PNGs of every public route at 390, 768 and 1440 px in <c>.local/theme-screens/&lt;name&gt;/</c>.
/// </summary>
public class ThemeBaselineCapture(Site<FullSiteFactory> site) : IClassFixture<Site<FullSiteFactory>>
{
    public static readonly string[] Routes =
    [
        "/", "/buy", "/sell", "/rentals", "/relocate", "/home-valuation", "/showing", "/relocation-guide",
        "/our-team", "/our-team/karly-rodrigue", "/our-team/sarah-smith", "/our-team/angela-fanguy",
        "/communities", "/communities/houma", "/communities/thibodaux", "/communities/bayou-cane",
        "/guides", "/contact", "/privacy", "/accessibility", "/does-not-exist",
    ];

    public static readonly int[] Widths = [390, 768, 1440];

    private static string Dir(string name) => RepoRoot.Combine(".local", "theme-screens", name);

    private async Task CaptureAsync(string baseUrl, string name)
    {
        var dir = Dir(name);
        Directory.CreateDirectory(dir);
        foreach (var w in Widths)
        {
            var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = w, Height = 900 }, IgnoreHTTPSErrors = true, ReducedMotion = ReducedMotion.Reduce });
            var page = await context.NewPageAsync();
            foreach (var route in Routes)
            {
                await page.GotoAsync(baseUrl.TrimEnd('/') + route, new() { WaitUntil = WaitUntilState.NetworkIdle });
                await page.EvaluateAsync("window.scrollTo(0, document.body.scrollHeight)");
                await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
                await page.EvaluateAsync("window.scrollTo(0, 0)");
                var file = (route == "/" ? "home" : route.Trim('/').Replace('/', '_')) + $"-{w}.png";
                await page.ScreenshotAsync(new() { Path = Path.Combine(dir, file), FullPage = true });
            }
            await context.CloseAsync();
        }
    }

    [ChromiumFact]
    public async Task Capture_every_public_route_at_three_widths_when_asked()
    {
        var baseUrl = Environment.GetEnvironmentVariable("BDR_CAPTURE_URL");
        var name = Environment.GetEnvironmentVariable("BDR_CAPTURE_NAME");
        if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(name)) return;
        await CaptureAsync(baseUrl, name);
    }

    [ChromiumFact]
    public async Task Capture_the_test_server_in_one_theme_when_asked()
    {
        var theme = Environment.GetEnvironmentVariable("BDR_CAPTURE_LOCAL");
        var name = Environment.GetEnvironmentVariable("BDR_CAPTURE_NAME");
        if (string.IsNullOrWhiteSpace(theme) || string.IsNullOrWhiteSpace(name)) return;
        await site.Factory.PrepareAsync();
        await site.Factory.SetThemeAsync(theme == "classic" ? null : theme);
        await CaptureAsync(site.BaseUrl, name);
    }

    [Fact]
    public void Compare_two_capture_folders_when_asked()
    {
        var a = Environment.GetEnvironmentVariable("BDR_COMPARE_A");
        var b = Environment.GetEnvironmentVariable("BDR_COMPARE_B");
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return;
        var lines = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Dir(a), "*.png").Select(Path.GetFileName).OrderBy(f => f, StringComparer.Ordinal))
        {
            var other = Path.Combine(Dir(b), file!);
            if (!File.Exists(other)) { lines.Add($"{file}: missing in {b}"); continue; }
            using var x = SKBitmap.Decode(Path.Combine(Dir(a), file!));
            using var y = SKBitmap.Decode(other);
            if (x.Width != y.Width || x.Height != y.Height) { lines.Add($"{file}: size {x.Width}x{x.Height} vs {y.Width}x{y.Height}"); continue; }
            long diff = 0;
            for (var py = 0; py < x.Height; py++)
                for (var px = 0; px < x.Width; px++)
                    if (x.GetPixel(px, py) != y.GetPixel(px, py)) diff++;
            lines.Add($"{file}: {100.0 * diff / ((long)x.Width * x.Height):0.000}% of pixels differ ({diff})");
        }
        File.WriteAllLines(Path.Combine(RepoRoot.Combine(".local", "theme-screens"), $"compare-{a}-vs-{b}.txt"), lines);
    }
}
