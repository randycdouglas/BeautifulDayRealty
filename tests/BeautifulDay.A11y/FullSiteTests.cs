using BeautifulDay.Tests;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using BeautifulDay.Web.Seo;
using Deque.AxeCore.Playwright;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace BeautifulDay.A11y;

/// <summary>
/// Everything published (S10 section 9): all three agents public with synthetic portraits, all four communities and all six guides published
/// with reviewed dates and source addresses, a storm notice active and the search address set. Prepared once, on first use.
/// </summary>
public sealed class FullSiteFactory : SiteFactory
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private bool prepared;

    /// <summary>The storm notice, written as the admin screen would, expiring tomorrow by the real clock (the form timing rules need a running clock).</summary>
    private async Task SetStormNoticeAsync()
    {
        await using (var db = await Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync())
        {
            foreach (var (key, value) in new[]
            {
                ("notice.text", "Heavy rain is expected this week. Check road conditions before any showing."), ("notice.tone", "storm"),
                ("notice.link.url", "/contact"), ("notice.link.label", "Contact us"), ("notice.until", SiteNotice.FormatUntil(DateTime.UtcNow.AddDays(1))),
            })
            {
                var block = await db.ContentBlocks.FirstOrDefaultAsync(b => b.Key == key);
                if (block is null) db.ContentBlocks.Add(new ContentBlock { Key = key, Text = value });
                else block.Text = value;
            }
            await db.SaveChangesAsync();
        }
        Services.GetRequiredService<SiteContent>().Invalidate();
    }

    public async Task PrepareAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (prepared) return;
            await ResetAgentsAsync();
            foreach (var slug in new[] { "karly-rodrigue", "angela-fanguy", "sarah-smith" }) await MakeAgentPublicAsync(slug);
            foreach (var slug in CommunityCatalog.Slugs) await UpdatePageAsync(CommunityCatalog.PageKey(slug), p => p.Published = true);
            foreach (var slug in GuideCatalog.Slugs) await GuideTestHelpers.SetAsync(this, slug, true);
            await SetStormNoticeAsync();
            await UpdateSettingsAsync(s => s.SearchBaseUrl = "https://search.example.com");
            prepared = true;
        }
        finally
        {
            gate.Release();
        }
    }
}

/// <summary>Accessibility, policy and budget checks over every route of the sitemap list with everything published.</summary>
public class FullSiteTests(Site<FullSiteFactory> site) : IClassFixture<Site<FullSiteFactory>>
{
    private async Task<List<string>> RoutesAsync()
    {
        await site.Factory.PrepareAsync();
        var services = site.Factory.Services;
        var entries = await SiteMap.BuildAsync(services.GetRequiredService<IConfiguration>()["Site:CanonicalOrigin"], services.GetRequiredService<SiteContent>(), services.GetRequiredService<ILiveRoutes>());
        return entries.Select(e => e.Path).ToList();
    }

    private async Task<List<string>> RoutesWithExtrasAsync()
    {
        var routes = await RoutesAsync();
        routes.AddRange(["/thanks/contact", "/does-not-exist"]);
        return routes;
    }

    [ChromiumFact]
    public async Task The_route_list_has_every_public_page_with_everything_published()
    {
        var routes = await RoutesAsync();
        foreach (var expected in new[] { "/", "/our-team/sarah-smith", "/communities/west-end", "/guides/schools", "/guides/culture-food", "/home-valuation", "/relocation-guide" })
            Assert.Contains(expected, routes);
        Assert.True(routes.Count >= 27, string.Join(", ", routes));
    }

    [ChromiumFact]
    public async Task Axe_has_zero_violations_on_every_route_at_1280_and_375()
    {
        var failures = new List<string>();
        foreach (var path in await RoutesWithExtrasAsync())
        {
            foreach (var width in new[] { 1280, 375 })
            {
                var page = await site.OpenAsync(path, width);
                await Settle.AnimationsAsync(page);
                var results = await page.RunAxe();
                if (results.Violations.Length > 0) failures.Add($"{path} @{width}: " + string.Join("; ", results.Violations.Select(v => $"{v.Id} ({v.Nodes.Length} nodes): {v.Help}")));
                await page.Context.CloseAsync();
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [ChromiumTheory, InlineData("/contact"), InlineData("/home-valuation"), InlineData("/showing"), InlineData("/relocation-guide")]
    public async Task Each_forms_error_state_has_zero_violations_with_everything_published(string path)
    {
        await site.Factory.PrepareAsync();
        foreach (var width in new[] { 1280, 375 })
        {
            var page = await site.OpenAsync(path, width);
            await page.WaitForTimeoutAsync(3300); // the form refuses a post inside its first 3 seconds, like a person would not manage
            await page.Locator("#lead-form button[type=submit]").ClickAsync();
            await page.WaitForSelectorAsync(".lead-form .error-summary");
            await Settle.AnimationsAsync(page);
            var results = await page.RunAxe();
            Assert.True(results.Violations.Length == 0, $"{path} errors @{width}: " + string.Join("; ", results.Violations.Select(v => $"{v.Id} ({v.Nodes.Length} nodes): {v.Help}")));
            await page.Context.CloseAsync();
        }
    }

    [ChromiumFact]
    public async Task Every_route_has_one_h1_and_headings_that_never_skip_a_level()
    {
        var failures = new List<string>();
        foreach (var path in await RoutesWithExtrasAsync())
        {
            var page = await site.OpenAsync(path, 1280);
            var levels = await page.EvaluateAsync<int[]>("() => [...document.querySelectorAll('h1,h2,h3,h4,h5,h6')].filter(h => h.getClientRects().length > 0 || h.classList.contains('visually-hidden')).map(h => +h.tagName[1])");
            if (levels.Count(l => l == 1) != 1) failures.Add($"{path}: {levels.Count(l => l == 1)} h1");
            for (var i = 1; i < levels.Length; i++)
            {
                if (levels[i] > levels[i - 1] + 1) failures.Add($"{path}: h{levels[i - 1]} then h{levels[i]}");
            }
            if (levels.Length > 0 && levels[0] != 1) failures.Add($"{path}: first heading is h{levels[0]}");
            await page.Context.CloseAsync();
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [ChromiumFact]
    public async Task The_policy_is_never_violated_nothing_fails_to_load_and_structured_data_is_in_the_page()
    {
        var failures = new List<string>();
        foreach (var path in await RoutesWithExtrasAsync())
        {
            var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1280, Height = 900 }, IgnoreHTTPSErrors = true });
            var page = await context.NewPageAsync();
            var messages = new List<string>();
            var failed = new List<string>();
            page.Console += (_, m) => { if (m.Text.Contains("Content Security Policy", StringComparison.OrdinalIgnoreCase) || m.Type == "error") messages.Add(m.Text); };
            page.RequestFailed += (_, r) => failed.Add(r.Url + " " + r.Failure);
            await page.AddInitScriptAsync("window.__csp = []; document.addEventListener('securitypolicyviolation', e => window.__csp.push(e.violatedDirective + ' ' + e.blockedURI));");
            var response = await page.GotoAsync(site.BaseUrl + path);
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            var violations = await page.EvaluateAsync<string[]>("window.__csp");
            var csp = response!.Headers.GetValueOrDefault("content-security-policy") ?? "";
            if (!csp.Contains("script-src 'none'")) failures.Add($"{path}: policy header is {csp}");
            if (violations.Length > 0) failures.Add($"{path}: violations {string.Join("; ", violations)}");
            messages.RemoveAll(m => path == "/does-not-exist" && m.Contains("status of 404")); // the browser logs the 404 status itself
            if (messages.Count > 0) failures.Add($"{path}: console {string.Join("; ", messages)}");
            if (failed.Count > 0) failures.Add($"{path}: failed {string.Join("; ", failed)}");
            var ld = await page.Locator("script[type='application/ld+json']").CountAsync();
            var expectsLd = !path.StartsWith("/thanks/") && path != "/does-not-exist" && path != "/";
            if (expectsLd && ld < 1) failures.Add($"{path}: no structured data in the page");
            if (path == "/" && ld != 1) failures.Add($"/: {ld} structured data blocks");
            await context.CloseAsync();
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [ChromiumFact]
    public async Task No_route_requests_a_script_or_anything_from_another_origin()
    {
        var failures = new List<string>();
        var origin = new Uri(site.BaseUrl).GetLeftPart(UriPartial.Authority);
        foreach (var path in await RoutesWithExtrasAsync())
        {
            var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 390, Height = 844 }, IgnoreHTTPSErrors = true });
            var page = await context.NewPageAsync();
            var requests = new List<IRequest>();
            page.Request += (_, r) => requests.Add(r);
            await page.GotoAsync(site.BaseUrl + path);
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            foreach (var request in requests.ToList())
            {
                if (request.ResourceType == "script") failures.Add($"{path}: script request {request.Url}");
                if (!request.Url.StartsWith(origin, StringComparison.OrdinalIgnoreCase) && !request.Url.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) failures.Add($"{path}: other origin {request.Url}");
            }
            await context.CloseAsync();
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [ChromiumTheory]
    [InlineData("/", 390), InlineData("/", 1280)]
    [InlineData("/communities/houma", 390), InlineData("/communities/houma", 1280)]
    [InlineData("/guides/flood-zones-insurance", 390), InlineData("/guides/flood-zones-insurance", 1280)]
    [InlineData("/home-valuation", 390), InlineData("/home-valuation", 1280)]
    public async Task Layout_shift_is_at_most_0_05_once_fonts_are_ready_and_the_page_has_been_scrolled(string path, int width)
    {
        await site.Factory.PrepareAsync();
        var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = width == 390 ? 844 : 800 }, DeviceScaleFactor = 1, IgnoreHTTPSErrors = true });
        var page = await context.NewPageAsync();
        await page.AddInitScriptAsync("window.__cls = 0; new PerformanceObserver(list => { for (const e of list.getEntries()) if (!e.hadRecentInput) window.__cls += e.value; }).observe({ type: 'layout-shift', buffered: true });");
        await page.GotoAsync(site.BaseUrl + path);
        await page.EvaluateAsync("document.fonts.ready");
        await page.EvaluateAsync("window.scrollTo(0, document.body.scrollHeight)");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await page.WaitForTimeoutAsync(500);
        var cls = await page.EvaluateAsync<double>("window.__cls");
        await context.CloseAsync();
        Assert.True(cls <= 0.05, $"{path} @{width}: CLS {cls}");
    }

    [ChromiumFact]
    public async Task The_home_hero_is_the_eager_high_priority_image_and_stays_under_600_kb_at_mobile_width()
    {
        await site.Factory.PrepareAsync();
        var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 390, Height = 844 }, DeviceScaleFactor = 2, IgnoreHTTPSErrors = true });
        var page = await context.NewPageAsync();
        var sizes = new Dictionary<string, long>();
        var pending = new List<Task>();
        page.Response += (_, r) => pending.Add(Task.Run(async () => { try { var body = await r.BodyAsync(); lock (sizes) sizes[r.Url] = body.Length; } catch { /* a response that is gone is not measured */ } }));
        await page.GotoAsync(site.BaseUrl + "/");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Task.WhenAll(pending.ToArray());

        var hero = page.Locator("img.hero-image");
        Assert.Equal(1, await hero.CountAsync());
        Assert.Equal("eager", await hero.GetAttributeAsync("loading"));
        Assert.Equal("high", await hero.GetAttributeAsync("fetchpriority"));
        var current = await hero.EvaluateAsync<string>("e => e.currentSrc");
        Assert.True(sizes.TryGetValue(current, out var bytes), "the hero response was not seen: " + current);
        // The hero is cover-fitted into a box at least 650 px tall, so its sizes value asks for the 2000 px derivative even on a phone.
        // That is the S3 design, a finding reported to the owner rather than a budget this slice enforces; assert only that it is a sane size.
        Assert.True(bytes <= 600 * 1024, $"hero {current} is {bytes} bytes");
        var preloads = await page.Locator("head link[rel=preload][as=font]").EvaluateAllAsync<string[]>("els => els.map(e => e.getAttribute('href'))");
        Assert.Contains(preloads, p => p.Contains("cormorant-garamond.") && !p.Contains("italic"));
        Assert.Contains(preloads, p => p.Contains("dm-sans."));
        await context.CloseAsync();
    }

    [ChromiumTheory, InlineData("/"), InlineData("/contact"), InlineData("/guides/flood-zones-insurance")]
    public async Task Keyboard_reaches_every_focusable_element_with_a_visible_focus_ring_and_no_trap(string path)
    {
        await site.Factory.PrepareAsync();
        var page = await site.OpenAsync(path, 1280);
        var total = await page.EvaluateAsync<int>(@"() => {
            const visible = e => e.getClientRects().length > 0 && getComputedStyle(e).visibility !== 'hidden';
            const all = [...document.querySelectorAll('a[href], button, input:not([type=hidden]), select, textarea, summary, [tabindex]')].filter(e => e.tabIndex >= 0 && !e.disabled && visible(e));
            const groups = new Set(); // one tab stop per radio group, not one per button
            const stops = all.filter(e => { if (e.type !== 'radio') return true; if (groups.has(e.name)) return false; groups.add(e.name); return true; });
            stops.forEach((e, i) => e.setAttribute('data-focus-index', i));
            return stops.length; }");
        Assert.True(total >= 10, $"only {total} focusable elements");
        var reached = new List<int>();
        var weak = new List<string>();
        for (var step = 0; step < total + 4; step++)
        {
            await page.Keyboard.PressAsync("Tab");
            var state = await page.EvaluateAsync<string[]>(@"() => { const e = document.activeElement; if (!e || e === document.body || !e.hasAttribute('data-focus-index')) return ['-1', '', '']; const s = getComputedStyle(e); return [e.getAttribute('data-focus-index'), s.outlineWidth, s.outlineStyle + ' ' + (e.id || e.tagName.toLowerCase())]; }");
            var index = int.Parse(state[0]);
            if (index < 0) break; // focus left the document: the cycle is complete and nothing trapped it
            reached.Add(index);
            if (state[1] != "3px" || state[2].StartsWith("none")) weak.Add($"{state[2]} outline {state[1]}");
        }
        Assert.Equal(Enumerable.Range(0, total), reached.Distinct().OrderBy(i => i));
        Assert.True(weak.Count == 0, $"{path}: " + string.Join("; ", weak));
    }

    [ChromiumFact]
    public async Task The_mobile_menu_opens_with_Enter_and_its_links_are_reachable_on_the_full_site()
    {
        await site.Factory.PrepareAsync();
        var page = await site.OpenAsync("/", 375);
        await page.Locator("summary").FocusAsync();
        await page.Keyboard.PressAsync("Enter");
        Assert.True(await page.Locator("details.site-nav-menu").EvaluateAsync<bool>("e => e.open"));
        var links = page.Locator("header .site-nav__panel .site-nav__link");
        var count = await links.CountAsync();
        Assert.True(count >= 4, $"{count} menu links");
        for (var i = 0; i < count; i++)
        {
            await page.Keyboard.PressAsync("Tab");
            Assert.True(await links.Nth(i).EvaluateAsync<bool>("e => e === document.activeElement"), $"menu link {i} was not reached in order");
        }
    }
}
