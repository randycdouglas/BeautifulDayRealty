using BeautifulDay.Tests;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace BeautifulDay.A11y;

/// <summary>S8 acceptance: with a search address set in the test host, the pages that carry the new search buttons pass axe at 1280 and 375.</summary>
public class SearchAccessibilityTests(Site<SiteFactory> site) : IClassFixture<Site<SiteFactory>>
{
    private async Task SetAddressAsync(string address) => await site.Factory.UpdateSettingsAsync(s => s.SearchBaseUrl = address);

    [ChromiumTheory, InlineData("/buy"), InlineData("/communities/houma"), InlineData("/"), InlineData("/rentals")]
    public async Task Pages_with_search_buttons_have_zero_axe_violations(string path)
    {
        await SetAddressAsync("https://search.example.com");
        try
        {
            foreach (var width in new[] { 1280, 375 })
            {
                var page = await site.OpenAsync(path, width);
                Assert.NotEmpty(await page.Locator("a[href^='https://search.example.com']").AllAsync());
                var results = await page.RunAxe();
                Assert.True(results.Violations.Length == 0, $"{path} @{width}: " + string.Join("; ", results.Violations.Select(v => $"{v.Id} ({v.Nodes.Length} nodes): {v.Help}")));
            }
        }
        finally
        {
            await SetAddressAsync("");
        }
    }
}
