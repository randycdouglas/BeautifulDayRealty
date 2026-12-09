using BeautifulDay.Tests;
using BeautifulDay.Web.Themes;
using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;
using SkiaSharp;

namespace BeautifulDay.A11y;

/// <summary>S12 section 10.4: every public route, in each registered theme, at 390, 768 and 1440 px. Classic must give exactly today's results.</summary>
public class ThemeAccessibilityTests(Site<FullSiteFactory> site) : IClassFixture<Site<FullSiteFactory>>
{
    private static readonly int[] Widths = [390, 768, 1440];

    public static TheoryData<string> Themes()
    {
        var data = new TheoryData<string>();
        foreach (var theme in new ThemeRegistry([ClassicTheme.Definition, SignatureTheme.Definition]).All) data.Add(theme.Key);
        return data;
    }

    private async Task<List<string>> RoutesAsync(string theme)
    {
        var routes = await ClassicGoldenTests.RoutesAsync(site.Factory);
        await site.Factory.SetThemeAsync(theme == "classic" ? null : theme);
        return routes;
    }

    private static string Describe(IEnumerable<AxeResultItem> violations) => string.Join("; ", violations.Select(v => $"{v.Id} ({v.Nodes.Length} nodes): {v.Help}"));

    [ChromiumTheory, MemberData(nameof(Themes))]
    public async Task Axe_has_zero_violations_on_every_route_at_three_widths(string theme)
    {
        var failures = new List<string>();
        foreach (var path in await RoutesAsync(theme))
            foreach (var width in Widths)
            {
                var page = await site.OpenAsync(path, width);
                await Settle.AnimationsAsync(page);
                var results = await page.RunAxe();
                if (results.Violations.Length > 0) failures.Add($"{theme} {path} @{width}: " + Describe(results.Violations));
                await page.Context.CloseAsync();
            }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [ChromiumTheory, MemberData(nameof(Themes))]
    public async Task Each_forms_error_state_has_zero_violations(string theme)
    {
        await RoutesAsync(theme);
        var failures = new List<string>();
        foreach (var path in new[] { "/contact", "/home-valuation", "/showing", "/relocation-guide" })
            foreach (var width in Widths)
            {
                var page = await site.OpenAsync(path, width);
                await page.WaitForTimeoutAsync(3300); // the form refuses a post inside its first 3 seconds
                await page.Locator("#lead-form button[type=submit]").ClickAsync();
                await page.WaitForSelectorAsync(".lead-form .error-summary");
                await Settle.AnimationsAsync(page);
                var results = await page.RunAxe();
                if (results.Violations.Length > 0) failures.Add($"{theme} {path} errors @{width}: " + Describe(results.Violations));
                await page.Context.CloseAsync();
            }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [ChromiumTheory, MemberData(nameof(Themes))]
    public async Task No_route_scrolls_sideways_at_320_390_768_and_1440(string theme)
    {
        var failures = new List<string>();
        foreach (var path in await RoutesAsync(theme))
            foreach (var width in new[] { 320, 390, 768, 1440 })
            {
                var page = await site.OpenAsync(path, width);
                if (await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth")) failures.Add($"{theme} {path} @{width}");
                await page.Context.CloseAsync();
            }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [ChromiumTheory, MemberData(nameof(Themes))]
    public async Task Reduced_motion_removes_every_transition_and_animation_on_home(string theme)
    {
        await RoutesAsync(theme);
        var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1440, Height = 900 }, ReducedMotion = ReducedMotion.Reduce, IgnoreHTTPSErrors = true });
        var page = await context.NewPageAsync();
        await page.GotoAsync(site.BaseUrl + "/");
        var moving = await page.EvaluateAsync<string[]>(@"() => [...document.querySelectorAll('*')].filter(e => { const s = getComputedStyle(e); return s.transitionDuration.split(',').some(d => parseFloat(d) > 0) || s.animationDuration.split(',').some(d => parseFloat(d) > 0); }).map(e => e.tagName + '.' + e.className).slice(0, 10)");
        Assert.True(moving.Length == 0, theme + ": " + string.Join(", ", moving));
        await context.CloseAsync();
    }

    [ChromiumFact]
    public async Task Signature_header_links_and_buttons_are_at_least_44_px_and_one_column_at_390()
    {
        await RoutesAsync("signature");
        var page = await site.OpenAsync("/", 390);
        var small = await page.EvaluateAsync<string[]>(@"() => [...document.querySelectorAll('.links a, .button, .btn, .footer-list a')].filter(e => { const r = e.getBoundingClientRect(); return r.height > 0 && (r.height < 43.5 || r.width < 43.5); }).map(e => e.textContent.trim() + ' ' + Math.round(e.getBoundingClientRect().width) + 'x' + Math.round(e.getBoundingClientRect().height))");
        Assert.True(small.Length == 0, string.Join("; ", small));
        foreach (var (selector, name) in new[] { (".quick", "quick links"), (".tile-grid", "cards"), (".footergrid", "footer") })
        {
            var columns = await page.EvaluateAsync<int>($"() => {{ const e = document.querySelector('{selector}'); return e ? getComputedStyle(e).gridTemplateColumns.split(' ').length : 1; }}");
            Assert.True(columns == 1, $"{name} has {columns} columns at 390 px");
        }
        Assert.Equal("column", await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelector('.nav')).flexDirection"));
        await page.Context.CloseAsync();
    }

    [ChromiumFact]
    public async Task Signature_tab_order_on_home_and_a_visible_three_pixel_focus_ring_everywhere_it_lands()
    {
        await RoutesAsync("signature");
        var page = await site.OpenAsync("/", 1440);
        var order = new List<string>();
        var first = new List<string>();
        var problems = new List<string>();
        for (var i = 0; i < 16; i++)
        {
            await page.Keyboard.PressAsync("Tab");
            var info = await page.EvaluateAsync<string[]>(@"() => {
                const e = document.activeElement;
                const target = e.closest('.tile') && e.classList.contains('tile__link') ? e.closest('.tile') : e;
                const s = getComputedStyle(target);
                const region = e.closest('.notice-bar') ? 'notice' : e.closest('header') ? 'header' : e.closest('.hero') ? 'hero' : e.closest('.quick') ? 'quick' : e.closest('footer') ? 'footer' : 'content';
                return [e.className.split(' ')[0] || e.tagName.toLowerCase(), region, s.outlineWidth, s.outlineStyle, s.outlineColor];
            }");
            order.Add(info[1]);
            first.Add(info[0]);
            if (info[3] == "none" || double.Parse(info[2].Replace("px", ""), System.Globalization.CultureInfo.InvariantCulture) < 3) problems.Add($"focus {i} ({info[0]}, {info[1]}) outline {info[2]} {info[3]}");
        }
        Assert.Equal("skip-link", first[0]);
        Assert.Equal(["notice", "header"], order.Skip(1).Take(2).ToArray()); // notice link, then the logo
        Assert.True(order.IndexOf("hero") > order.IndexOf("header") && order.IndexOf("quick") > order.IndexOf("hero"), string.Join(",", order));
        Assert.True(problems.Count == 0, string.Join("\n", problems));
        // A card exposes exactly one link.
        Assert.Equal(0, await page.EvaluateAsync<int>("() => [...document.querySelectorAll('.tile')].filter(t => t.querySelectorAll('a').length !== 1).length"));
        await page.Context.CloseAsync();
    }

    private static double Luminance(SKColor c)
    {
        double Ch(byte v) { var s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * Ch(c.Red) + 0.7152 * Ch(c.Green) + 0.0722 * Ch(c.Blue);
    }

    [ChromiumTheory]
    [InlineData(390), InlineData(1440)]
    public async Task Signature_hero_text_keeps_4_5_to_1_against_the_photograph_and_scrim(int width)
    {
        await RoutesAsync("signature");
        var page = await site.OpenAsync("/", width, width == 390 ? 844 : 900);
        // The boxes of the lines of text themselves (not the wider blocks that hold them).
        var boxes = await page.EvaluateAsync<double[][]>("() => [...document.querySelectorAll('.hero--home .copy h1, .hero--home .copy .hero__lede, .hero--home .copy .eyebrow')].flatMap(e => { const r = document.createRange(); r.selectNodeContents(e); return [...r.getClientRects()].filter(b => b.width > 2 && b.height > 2).map(b => [b.left, b.top + scrollY, b.width, b.height]); })");
        await page.EvaluateAsync("() => document.querySelectorAll('.hero .copy').forEach(e => { e.style.visibility = 'hidden'; })");
        var bytes = await page.ScreenshotAsync(new() { FullPage = true });
        using var bitmap = SKBitmap.Decode(bytes);
        var failures = new List<string>();
        foreach (var b in boxes)
            foreach (var (x, y) in new[] { (b[0] + 2, b[1] + 2), (b[0] + b[2] - 2, b[1] + 2), (b[0] + 2, b[1] + b[3] - 2), (b[0] + b[2] - 2, b[1] + b[3] - 2), (b[0] + b[2] / 2, b[1] + b[3] / 2) })
            {
                var px = bitmap.GetPixel((int)Math.Clamp(x, 0, bitmap.Width - 1), (int)Math.Clamp(y, 0, bitmap.Height - 1));
                var ratio = (Luminance(SKColors.White) + 0.05) / (Luminance(px) + 0.05);
                if (ratio < 4.5) failures.Add($"{ratio:0.0}:1 at {x:0},{y:0}");
            }
        Assert.True(failures.Count == 0, string.Join("; ", failures));
        await page.Context.CloseAsync();
    }

    private static readonly (string Path, string Slug)[] Forms = [("/contact", "contact"), ("/home-valuation", "valuation"), ("/showing", "showing"), ("/relocation-guide", "relocation-guide")];

    [ChromiumTheory, MemberData(nameof(Themes))]
    public async Task Each_form_can_be_filled_and_sent_by_keyboard_alone_at_390(string theme)
    {
        await RoutesAsync(theme);
        var failures = new List<string>();
        foreach (var (path, slug) in Forms)
        {
            var page = await site.OpenAsync(path, 390, 844);
            await page.WaitForTimeoutAsync(3300);
            await page.Locator("#lead-form input:not([type=hidden]):not([tabindex='-1'])").First.FocusAsync();
            for (var guard = 0; guard < 40; guard++)
            {
                var kind = await page.EvaluateAsync<string>("() => { const e = document.activeElement; return e.tagName === 'SELECT' ? 'select' : e.tagName === 'TEXTAREA' ? 'text' : e.tagName === 'INPUT' ? (e.type === 'radio' ? 'radio' : e.type === 'email' ? 'email' : e.type === 'tel' ? 'tel' : e.type === 'checkbox' ? 'check' : 'text') : e.tagName === 'BUTTON' ? 'button' : 'other'; }");
                if (kind == "button") break;
                switch (kind)
                {
                    case "email": await page.Keyboard.TypeAsync("pat@example.test"); break;
                    case "tel": await page.Keyboard.TypeAsync("985 555 0100"); break;
                    case "text": await page.Keyboard.TypeAsync("3 Example Way"); break;
                    case "select": await page.Keyboard.PressAsync("ArrowDown"); break;
                    case "radio": await page.Keyboard.PressAsync("Space"); break;
                }
                await page.Keyboard.PressAsync("Tab");
            }
            await page.Keyboard.PressAsync("Enter");
            try { await page.WaitForURLAsync("**/thanks/**", new() { Timeout = 8000 }); }
            catch (TimeoutException) { failures.Add($"{theme} {path}: did not reach the thanks page (at {page.Url})"); }
            await page.Context.CloseAsync();
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [ChromiumFact]
    public async Task The_previewed_home_page_and_the_appearance_pages_have_zero_violations()
    {
        await RoutesAsync("classic");
        var failures = new List<string>();
        foreach (var width in Widths)
        {
            var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = width, Height = 900 }, IgnoreHTTPSErrors = true });
            var page = await context.NewPageAsync();
            context.SetDefaultTimeout(90000); // the sweeps run beside other test classes
            await page.GotoAsync(site.BaseUrl + "/account/login");
            await page.Locator("#Email").FillAsync(SiteFactory.AdminEmail);
            await page.Locator("#Password").FillAsync(SiteFactory.AdminPassword);
            await page.Locator("form button[type=submit]").First.ClickAsync();
            await page.WaitForURLAsync("**/admin");
            foreach (var path in new[] { "/admin/appearance", "/admin/appearance/use/signature" })
            {
                await page.GotoAsync(site.BaseUrl + path);
                await Settle.AnimationsAsync(page);
                var results = await page.RunAxe();
                if (results.Violations.Length > 0) failures.Add($"{path} @{width}: " + Describe(results.Violations));
            }
            await page.GotoAsync(site.BaseUrl + "/admin/appearance");
            var popup = await context.RunAndWaitForPageAsync(async () => await page.Locator("form[action='/admin/appearance/preview'] button").Nth(1).ClickAsync());
            await popup.WaitForLoadStateAsync();
            await Settle.AnimationsAsync(popup);
            if (await popup.Locator("aside.preview-bar").CountAsync() != 1) failures.Add($"preview @{width}: no preview bar");
            var preview = await popup.RunAxe();
            if (preview.Violations.Length > 0) failures.Add($"preview @{width}: " + Describe(preview.Violations));
            await context.CloseAsync();
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
}

/// <summary>
/// Evidence and card pictures, silent unless asked. <c>BDR_CAPTURE_THEME_PREVIEWS=1</c> writes the two Appearance card pictures
/// (1200 x 750, top of the home page) into <c>wwwroot/images/themes</c>.
/// </summary>
public class ThemeCardPictures(Site<SiteFactory> site) : IClassFixture<Site<SiteFactory>>
{
    [ChromiumFact]
    public async Task Capture_the_card_pictures_when_asked()
    {
        if (Environment.GetEnvironmentVariable("BDR_CAPTURE_THEME_PREVIEWS") != "1") return;
        foreach (var key in new[] { "classic", "signature" })
        {
            await site.Factory.SetThemeAsync(key == "classic" ? null : key);
            var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1200, Height = 750 }, IgnoreHTTPSErrors = true, ReducedMotion = ReducedMotion.Reduce });
            var page = await context.NewPageAsync();
            await page.GotoAsync(site.BaseUrl + "/", new() { WaitUntil = WaitUntilState.NetworkIdle });
            var png = await page.ScreenshotAsync(new() { Clip = new() { X = 0, Y = 0, Width = 1200, Height = 750 } });
            using var bitmap = SKBitmap.Decode(png);
            using var image = SKImage.FromBitmap(bitmap);
            var quality = 82;
            SKData data;
            do { data = image.Encode(SKEncodedImageFormat.Webp, quality); quality -= 8; } while (data.Size > 115_000 && quality > 20);
            var dir = RepoRoot.Combine("src", "BeautifulDay.Web", "wwwroot", "images", "themes");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, key + ".webp"), data.ToArray());
            await context.CloseAsync();
        }
        await site.Factory.SetThemeAsync(null);
    }
}
