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
        foreach (var (selector, name) in new[] { (".quick-links__list", "quick links"), (".tile-grid", "cards"), (".footergrid", "footer") })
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
                const target = e.closest('.tile') && e.classList.contains('tile__link') ? e.closest('.tile') : e.closest('.quick-link') && e.classList.contains('quick-link__link') ? e.closest('.quick-link') : e;
                const s = getComputedStyle(target);
                const region = e.closest('.notice-bar') ? 'notice' : e.closest('header') ? 'header' : e.closest('.hero') ? 'hero' : e.closest('.quick-links') ? 'quick' : e.closest('footer') ? 'footer' : 'content';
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

    // ---- S12b: quick links, both themes ----

    [ChromiumTheory, MemberData(nameof(Themes))]
    public async Task Quick_links_are_one_column_at_390_two_at_768_and_one_row_of_four_at_1440_without_sideways_scrolling(string theme)
    {
        await RoutesAsync(theme);
        foreach (var (width, expected) in new[] { (390, 1), (768, 2), (1440, 4) })
        {
            var page = await site.OpenAsync("/", width);
            var columns = await page.EvaluateAsync<int>("() => getComputedStyle(document.querySelector('.quick-links__list')).gridTemplateColumns.split(' ').length");
            Assert.True(columns == expected, $"{theme} @{width}: {columns} columns, expected {expected}");
            var rows = await page.EvaluateAsync<int>("() => new Set([...document.querySelectorAll('.quick-link')].map(e => Math.round(e.getBoundingClientRect().top))).size");
            Assert.True(width != 1440 || rows == 1, $"{theme} @1440: {rows} rows");
            Assert.False(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth"), $"{theme} @{width} scrolls sideways");
            await page.Context.CloseAsync();
        }
    }

    [ChromiumTheory, MemberData(nameof(Themes))]
    public async Task Every_quick_link_cell_is_at_least_44_px_at_390_and_its_link_covers_the_cell(string theme)
    {
        await RoutesAsync(theme);
        var page = await site.OpenAsync("/", 390);
        var problems = await page.EvaluateAsync<string[]>(@"() => [...document.querySelectorAll('.quick-link')].flatMap(li => {
            const r = li.getBoundingClientRect(); const a = li.querySelector('.quick-link__link');
            const after = getComputedStyle(a, '::after'); const out = [];
            if (r.width < 44 || r.height < 44) out.push('cell ' + Math.round(r.width) + 'x' + Math.round(r.height));
            if (after.position !== 'absolute' || after.top !== '0px' || after.bottom !== '0px' || after.left !== '0px' || after.right !== '0px' || getComputedStyle(li).position !== 'relative') out.push('click area does not cover the cell');
            return out; })");
        Assert.True(problems.Length == 0, $"{theme}: " + string.Join("; ", problems));
        await page.Context.CloseAsync();
    }

    [ChromiumTheory, MemberData(nameof(Themes))]
    public async Task Quick_links_follow_the_hero_buttons_in_tab_order_and_each_shows_a_three_pixel_outline_on_its_cell(string theme)
    {
        await RoutesAsync(theme);
        var page = await site.OpenAsync("/", 1440);
        var seen = new List<string>();
        var problems = new List<string>();
        for (var i = 0; i < 30; i++)
        {
            await page.Keyboard.PressAsync("Tab");
            var info = await page.EvaluateAsync<string[]>(@"() => {
                const e = document.activeElement; const cell = e.closest('.quick-link');
                const s = getComputedStyle(cell || e);
                const region = e.closest('.hero') ? 'hero' : cell ? 'quick' : e.closest('header') ? 'header' : e.closest('footer') ? 'footer' : 'other';
                return [region, s.outlineWidth, s.outlineStyle];
            }");
            seen.Add(info[0]);
            if (info[0] == "quick" && (info[2] == "none" || double.Parse(info[1].Replace("px", ""), System.Globalization.CultureInfo.InvariantCulture) < 3)) problems.Add($"quick link {seen.Count} outline {info[1]} {info[2]}");
        }
        var first = seen.IndexOf("quick");
        Assert.True(first > seen.IndexOf("hero") && seen.IndexOf("hero") >= 0, $"{theme}: {string.Join(",", seen)}");
        Assert.Equal(4, seen.Count(s => s == "quick"));
        Assert.Equal(new[] { "quick", "quick", "quick", "quick" }, seen.Skip(first).Take(4).ToArray()); // consecutive, in DOM order
        Assert.True(problems.Count == 0, string.Join("; ", problems));
        await page.Context.CloseAsync();
    }

    [ChromiumTheory, MemberData(nameof(Themes))]
    public async Task With_reduced_motion_hovering_a_quick_link_leaves_the_arrow_where_it_is(string theme)
    {
        await RoutesAsync(theme);
        var context = await site.Browser.NewContextAsync(new() { ViewportSize = new() { Width = 1440, Height = 900 }, ReducedMotion = ReducedMotion.Reduce, IgnoreHTTPSErrors = true });
        var page = await context.NewPageAsync();
        await page.GotoAsync(site.BaseUrl + "/");
        await page.Locator(".quick-link").Nth(1).HoverAsync();
        Assert.Equal("none", await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelectorAll('.quick-link__arrow')[1]).transform"));
        if (theme == "classic") Assert.Equal("28px", await page.EvaluateAsync<string>("() => getComputedStyle(document.querySelectorAll('.quick-link')[1], '::before').width"));
        await context.CloseAsync();
    }

    // ---- S12c: Classic quick links float over the home hero ----

    [ChromiumTheory]
    [InlineData(390), InlineData(768), InlineData(1440), InlineData(1920)]
    public async Task Classic_quick_links_panel_overlaps_the_home_hero_and_the_text_keeps_its_room(int width)
    {
        await RoutesAsync("classic");
        var page = await site.OpenAsync("/", width);
        var m = await page.EvaluateAsync<double[]>(@"() => { const h = document.querySelector('.hero--home'); const p = document.querySelector('.quick-links__panel'); const a = document.querySelector('.hero--home .actions');
            return [p.getBoundingClientRect().top, h.getBoundingClientRect().bottom, a.getBoundingClientRect().bottom, parseFloat(getComputedStyle(h).minHeight)]; }");
        var overlap = width == 390 ? 48 : 56;
        Assert.True(Math.Abs(m[0] - (m[1] - overlap)) <= 1, $"@{width}: panel top {m[0]} vs hero bottom {m[1]} minus {overlap}");
        Assert.True(m[0] - m[2] >= (width == 390 ? 50 : 80), $"@{width}: only {m[0] - m[2]} px between the buttons and the panel");
        Assert.Equal(width == 390 ? 668 : 706, m[3]);
        var style = await page.EvaluateAsync<string[]>("() => { const s = getComputedStyle(document.querySelector('.quick-links__panel')); return [s.backgroundColor, s.boxShadow]; }");
        Assert.Equal("rgb(255, 255, 255)", style[0]);
        Assert.NotEqual("none", style[1]);
        Assert.False(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth"), $"@{width} scrolls sideways");
        await page.Context.CloseAsync();
    }

    [ChromiumFact]
    public async Task Classic_quick_links_do_not_scroll_sideways_at_320_and_1920()
    {
        await RoutesAsync("classic");
        foreach (var width in new[] { 320, 1920 })
        {
            var page = await site.OpenAsync("/", width);
            Assert.False(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth > document.documentElement.clientWidth"), $"@{width} scrolls sideways");
            await page.Context.CloseAsync();
        }
    }

    [ChromiumFact]
    public async Task Classic_home_hero_keeps_todays_size_when_there_are_no_quick_links()
    {
        await RoutesAsync("classic");
        var keys = new[] { "search", "showing", "valuation", "guide" };
        var original = new Dictionary<string, string>();
        var seeded = System.Text.Json.JsonDocument.Parse(File.ReadAllText(RepoRoot.Combine("src", "BeautifulDay.Web", "Data", "Seed", "content.json"))).RootElement.GetProperty("blocks");
        foreach (var k in keys) original[k] = seeded.GetProperty($"home.quick.{k}.title").GetString()!;
        try
        {
            foreach (var k in keys) await site.Factory.UpdateBlockAsync($"home.quick.{k}.title", "");
            foreach (var (width, min) in new[] { (390, 620), (1440, 650) })
            {
                var page = await site.OpenAsync("/", width);
                Assert.Equal(0, await page.Locator(".quick-links").CountAsync());
                var s = await page.EvaluateAsync<string[]>("() => { const s = getComputedStyle(document.querySelector('.hero--home')); return [s.minHeight, s.marginBottom]; }");
                Assert.Equal([$"{min}px", "0px"], s);
                await page.Context.CloseAsync();
            }
        }
        finally { foreach (var k in keys) await site.Factory.UpdateBlockAsync($"home.quick.{k}.title", original[k]); }
    }

    [ChromiumFact]
    public async Task Classic_quick_links_sit_below_the_text_hero_when_the_home_page_has_no_photograph()
    {
        await RoutesAsync("classic");
        int? hero = null;
        await site.Factory.UpdatePageAsync("home", p => { hero = p.HeroMediaId; p.HeroMediaId = null; });
        try
        {
            var page = await site.OpenAsync("/", 1440);
            Assert.Equal(0, await page.Locator(".hero--home").CountAsync());
            var m = await page.EvaluateAsync<double[]>("() => [document.querySelector('.quick-links__panel').getBoundingClientRect().top, document.querySelector('.hero--text').getBoundingClientRect().bottom]");
            Assert.True(m[0] >= m[1] - 0.5, $"panel top {m[0]} above hero bottom {m[1]}");
            await page.Context.CloseAsync();
        }
        finally { await site.Factory.UpdatePageAsync("home", p => p.HeroMediaId = hero); }
    }

    [ChromiumFact]
    public async Task Classic_page_heroes_are_not_changed_by_the_home_overlap()
    {
        await RoutesAsync("classic");
        var media = await site.Factory.AddPortraitAsync();
        int? previous = null;
        await site.Factory.UpdatePageAsync("buy", p => { previous = p.HeroMediaId; p.HeroMediaId = media.Id; });
        try
        {
            var page = await site.OpenAsync("/buy", 1440);
            Assert.Equal(1, await page.Locator(".hero--page").CountAsync());
            var s = await page.EvaluateAsync<string[]>("() => { const h = document.querySelector('.hero--page'); const t = getComputedStyle(h.querySelector('.hero__text')); const s = getComputedStyle(h); return [s.minHeight, s.marginBottom, t.paddingBottom]; }");
            Assert.Equal(["340px", "0px", "40px"], s);
            await page.Context.CloseAsync();
        }
        finally { await site.Factory.UpdatePageAsync("buy", p => p.HeroMediaId = previous); }
    }

    [ChromiumTheory]
    [InlineData(1440), InlineData(1500), InlineData(1920)]
    public async Task Signature_headline_lines_are_each_one_line_on_wide_screens(int width)
    {
        await RoutesAsync("signature");
        var page = await site.OpenAsync("/", width, 900);
        var lines = await page.EvaluateAsync<int[]>("() => [...document.querySelectorAll('.hero--home h1 .hero__line')].map(e => { const r = document.createRange(); r.selectNodeContents(e); return new Set([...r.getClientRects()].filter(b => b.width > 2).map(b => Math.round(b.top))).size; })");
        Assert.True(lines.Length >= 2 && lines.All(n => n == 1), $"@{width}: line boxes per headline line = {string.Join(",", lines)}");
        await page.Context.CloseAsync();
    }

    [ChromiumFact]
    public async Task Signature_headline_never_ends_on_a_single_orphan_word_at_390_when_a_line_has_three_or_more_words()
    {
        await RoutesAsync("signature");
        var page = await site.OpenAsync("/", 390, 844);
        var orphans = await page.EvaluateAsync<string[]>(@"() => [...document.querySelectorAll('.hero--home h1 .hero__line')].flatMap(e => {
            const words = e.textContent.trim().split(/\s+/); if (words.length < 3) return [];
            const tops = []; const walker = document.createTreeWalker(e, NodeFilter.SHOW_TEXT);
            for (let n = walker.nextNode(); n; n = walker.nextNode()) {
                const re = /\S+/g; let m;
                while ((m = re.exec(n.data))) { const r = document.createRange(); r.setStart(n, m.index); r.setEnd(n, m.index + m[0].length); const b = r.getClientRects()[0]; if (b) tops.push(Math.round(b.top)); }
            }
            const counts = {}; tops.forEach(t => counts[t] = (counts[t] || 0) + 1);
            const lastTop = Math.max(...tops); /* an orphan is a single word on the last line; a three-word line on two lines must put one word alone on the first */ return counts[lastTop] === 1 ? [e.textContent.trim() + ' -> ' + JSON.stringify(counts)] : []; })");
        Assert.True(orphans.Length == 0, string.Join("; ", orphans));
        await page.Context.CloseAsync();
    }

    private static double Luminance(SKColor c)
    {
        double Ch(byte v) { var s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * Ch(c.Red) + 0.7152 * Ch(c.Green) + 0.0722 * Ch(c.Blue);
    }

    [ChromiumTheory]
    [InlineData(390), InlineData(1440), InlineData(1920)]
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
