using BeautifulDay.Tests;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace BeautifulDay.A11y;

/// <summary>S4 acceptance: with all three agents public (synthetic portraits), the team page, two profiles and the home page are clean and reflow.</summary>
public class TeamAccessibilityTests(Site<SiteFactory> site) : IClassFixture<Site<SiteFactory>>, IAsyncLifetime
{
    public static TheoryData<string> Routes => new() { "/", "/our-team", "/our-team/karly-rodrigue", "/our-team/angela-fanguy" };

    public async Task InitializeAsync()
    {
        var factory = site.Factory;
        foreach (var slug in new[] { "karly-rodrigue", "angela-fanguy", "sarah-smith" }) await factory.MakeAgentPublicAsync(slug);
        // Karly's profile has areas (seeded); Angela's has none, and a second portrait gives Karly a separate profile portrait.
        await factory.UpdateAgentAsync("angela-fanguy", a => a.AreasText = "");
        var profile = await factory.AddPortraitAsync(alt: "A second portrait of Karly", focusX: 75, focusY: 25);
        await factory.UpdateAgentAsync("karly-rodrigue", a => { a.ProfilePhotoMediaId = profile.Id; a.Bio = "A short biography written for the test."; });
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [ChromiumTheory, MemberData(nameof(Routes))]
    public async Task Axe_sweep_has_zero_violations_with_agents_public(string path)
    {
        foreach (var width in new[] { 1280, 375 })
        {
            var page = await site.OpenAsync(path, width);
            var results = await page.RunAxe();
            Assert.True(results.Violations.Length == 0, $"{path} @{width}: " + string.Join("; ", results.Violations.Select(v => $"{v.Id} ({v.Nodes.Length} nodes): {v.Help}")));
            await page.ScreenshotAsync(new() { Path = DefaultSiteTests.Shot($"team{path.Replace('/', '-')}-{width}.png"), FullPage = true });
        }
    }

    [ChromiumTheory, MemberData(nameof(Routes))]
    public async Task No_horizontal_scroll_at_320px_and_at_200_percent_text(string path)
    {
        var page = await site.OpenAsync(path, 320, 800);
        Assert.False(await Overflows(page), "horizontal scroll at 320px");
        await page.EvaluateAsync("document.documentElement.style.fontSize = '200%'");
        Assert.False(await Overflows(page), "horizontal scroll at 320px with 200% text");
        await page.SetViewportSizeAsync(1280, 900);
        Assert.False(await Overflows(page), "horizontal scroll at 1280px with 200% text");
    }

    private static Task<bool> Overflows(IPage page) =>
        page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth");
}
