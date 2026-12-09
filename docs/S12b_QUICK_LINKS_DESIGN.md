# S12b. Quick links bar: design (both themes) and the Signature headline wrap

Date: 2026-12-09. Architect document for the implementer. Build from this; where it and `S12_THEMES_DESIGN.md` disagree (the quick links in 13.3, the "Classic is frozen" rule T-3 for the home page only, the "no transforms" line in 13.2), this wins.

What the owner asked for: the row of four plain outlined buttons under the Signature home hero looks plain and should be "a little more stylish"; Classic should get something like it; and at about 1500 px wide the Signature headline wraps as "Every beautiful / day / begins with home."

What this slice delivers:

1. One shared `QuickLinks` component, rendered by `Home.razor` directly under the hero in **both** themes, styled separately by each theme's own stylesheet.
2. Nine new content blocks (a heading, and a title plus one-line description for each of the four links), editable under Content > Home page. **No migration.**
3. A Signature-only fix for the hero headline wrap.
4. A controlled, owner-approved change to frozen Classic: `site.css` gains one delimited block, the Classic home page gains one `<nav>`, and nothing else in Classic moves.

## 1. Findings in the current code (checked 2026-12-09)

- The Signature quick links are markup inside `SignatureHero.razor` (`<nav class="wrap quick">` holding one `SearchLink` and three `Cta`), styled by four `.quick` rules in `signature.css`. They are buttons, so they cannot carry a description.
- `Home.razor` already computes `searchHome` (null when no search address is configured) and has `Routes.IsLiveAsync`, `B(key)` and `LiveRoutes.KeyForHref`. Everything the bar needs is already on the page.
- Content blocks: `Seeder.SeedAsync` runs at every start in every environment and **inserts any key of `Data/Seed/content.json` that is missing**, never overwriting. A new key therefore reaches production with a deploy and no schema change. `B()` returns null for a blank block.
- Admin Content: blocks are grouped by the first key segment (`home` = "Home page"), sorted by key, and labeled by `ContentGroups.Describe`.
- Guards that pin Classic: `ClassicGoldenTests.Site_css_is_frozen` (length 20317, SHA-256 `e475cdd0…d80e`), `ClassicGoldenTests.Every_public_route_renders_the_golden_classic_html` (29 fixtures in `tests/BeautifulDay.Tests/Fixtures/classic-golden/`, rewritten by `BDR_UPDATE_GOLDEN=1`), and the local screenshot baseline `.local/theme-screens/classic-baseline/` compared through `ThemeBaselineCapture` (`BDR_CAPTURE_LOCAL`, `BDR_COMPARE_A`/`_B`). `FullSiteFactory` configures a search address, so the golden home page will contain all four links.
- `ThemeIntegrationTests.Nothing_but_the_look_changes…` requires every `<nav>` to have a non-blank `aria-label` and the heading outline to be identical in both themes. One shared markup satisfies both.
- `ThemeUnitTests.Signature_class_contract_covers_every_class_the_site_styles` requires every class a shared component emits and Classic styles to be styled by Signature too.
- Classic has no shadows, no radius and no cards; its idiom for a link list is a column with a hairline top rule (`.tile--text`, `.link-rule-list`). Its home hero text is bottom-aligned with 82 px (55 px on phones) under it, which leaves no room for an overlapping panel.

## 2. Decisions

| # | Decision |
| --- | --- |
| Q-1 | **One shared component**, `Components/Shared/QuickLinks.razor`, pure markup with parameters. Not themed-overridable, no theme test anywhere. `Home.razor` builds the items (the page owns the rules) |
| Q-2 | The quick links leave `SignatureHero.razor`; it returns to being only a hero. DOM order on home in both themes: hero, quick links, storm pointer, trust strip, the rest unchanged |
| Q-3 | **Signature**: keeps the white floating panel overlapping the hero, restyled as an editorial index (gold top rule, small heading, columns divided by hairlines, serif titles, descriptions, arrows) |
| Q-4 | **Classic**: its own flat band on ivory directly under the hero, **no overlap, no shadow, no box**: columns with a hairline top rule, in Classic's existing idiom. Overlap is rejected because the hero has no spare room and changing the hero would touch every photo-hero page |
| Q-5 | Each item is one link (the title) with a stretched click area over the whole cell, as the Signature cards already do. The screen-reader name stays short; the description is plain text beside it |
| Q-6 | Text is content: nine blocks in the `home` group, seeded, editable, blank hides. No migration, no content-update set |
| Q-7 | Classic's guards are re-pinned for exactly this change and gain a stronger check: `site.css` minus the one new block must still equal the S12 file byte for byte |
| Q-8 | The arrow shift is a `transform` transition. It is the only transform in either stylesheet and is removed under `prefers-reduced-motion` |

## 3. Markup

`src/BeautifulDay.Web/Components/Shared/QuickLinks.razor` (new):

```razor
@* Quick links under the home hero (S12b). Renders nothing without items. One link per item; the cell is the click target (CSS). *@
@if (Items.Count > 0)
{
    <nav class="quick-links" aria-label="Quick links">
        <div class="container quick-links__panel">
            @if (!string.IsNullOrWhiteSpace(Heading))
            {
                <h2 class="quick-links__title">@Heading</h2>
            }
            <ul class="quick-links__list">
                @foreach (var item in Items)
                {
                    <li class="quick-link">
                        @if (item.ExternalDestination is { } destination)
                        {
                            <ExternalLink Href="@item.Href" Destination="@destination" Class="quick-link__link">@item.Title</ExternalLink>
                        }
                        else
                        {
                            <a class="quick-link__link" href="@item.Href">@item.Title</a>
                        }
                        @if (!string.IsNullOrWhiteSpace(item.Text))
                        {
                            <p class="quick-link__text">@item.Text</p>
                        }
                        <span class="quick-link__arrow" aria-hidden="true">@(item.ExternalDestination is null ? "→" : "↗")</span>
                    </li>
                }
            </ul>
        </div>
    </nav>
}

@code {
    /// <summary>ExternalDestination: null for a page of this site; otherwise the words ExternalLink announces ("property search").</summary>
    public sealed record Item(string Title, string? Text, string Href, string? ExternalDestination = null);

    [Parameter] public string? Heading { get; set; }
    [Parameter, EditorRequired] public IReadOnlyList<Item> Items { get; set; } = [];
}
```

Notes:

- `<nav aria-label="Quick links">` (fixed, as today) plus a visible `<h2>`. The `h2` follows the hero `h1`, so the outline stays ordered. It is styled small (an eyebrow), not at section-heading size.
- The arrow is decorative (`aria-hidden`). The search item keeps `ExternalLink`'s hidden " (property search, external site)" text and `rel`.
- No inline style, no script, no theme test, no phone or address literal (existing guards apply).

`Home.razor`:

```razor
    </Hero>

    <QuickLinks Heading="@B("home.quick.headline")" Items="quickLinks" />

    @if (stormPointer is { } pointer)
```

```csharp
private readonly List<QuickLinks.Item> quickLinks = [];

// in OnLoadedAsync, after searchHome is set. Search first, then showing, valuation, relocation guide (the order used today).
if (searchHome is not null && B("home.quick.search.title") is { } searchTitle)
    quickLinks.Add(new(searchTitle, B("home.quick.search.text"), searchHome, "property search"));
foreach (var (key, href) in new[] { ("showing", "/showing"), ("valuation", "/home-valuation"), ("guide", "/relocation-guide") })
{
    if (await Routes.IsLiveAsync(LiveRoutes.KeyForHref(href)) && B($"home.quick.{key}.title") is { } title)
        quickLinks.Add(new(title, B($"home.quick.{key}.text"), href));
}
```

Rules (unchanged in meaning from S12): the search item only when a search address is configured, and it is the same address as the hero's "Explore properties" button; each request item only when its page is live (the rule `Cta` uses); additionally an item with a blank title is not shown. No items: no `<nav>` at all.

`SignatureHero.razor`: delete the `@if (Size == HeroSize.Large) { <nav class="wrap quick…">…</nav> }` block and fix the header comment. Nothing else.

## 4. Content

Add to `Data/Seed/content.json` (`blocks`), next to the other `home.` keys:

| Key | Seed text | Label in admin (Content > Home page) |
| --- | --- | --- |
| `home.quick.headline` | How can we help? | Quick links (under the big photo) – Heading |
| `home.quick.search.title` | Search homes | Quick links – Search homes link – Title |
| `home.quick.search.text` | Browse homes for sale in the area. | Quick links – Search homes link – One-line description |
| `home.quick.showing.title` | Request a showing | Quick links – Showing link – Title |
| `home.quick.showing.text` | Tell us which home you would like to see. | Quick links – Showing link – One-line description |
| `home.quick.valuation.title` | Request a home valuation | Quick links – Home value link – Title |
| `home.quick.valuation.text` | Talk with us about what your home could be worth. | Quick links – Home value link – One-line description |
| `home.quick.guide.title` | Request the relocation guide | Quick links – Relocation guide link – Title |
| `home.quick.guide.text` | Resources to help you plan a move to South Louisiana. | Quick links – Relocation guide link – One-line description |

- The copy makes no claim (no counts, no "best", no promise of an appointment or a price). Titles are the wording these links already carry on the site, in sentence case like the service cards.
- Existing sites receive the nine rows at the next start (insert-missing). Nothing is overwritten. Not added to `content-updates.json`.
- `ContentGroups.Describe`: add one branch before the generic rules for keys that start with `home.quick.`. The link name comes from a fixed map on the third segment (`search` → "Search homes link", `showing` → "Showing link", `valuation` → "Home value link", `guide` → "Relocation guide link"), never from the editable title; `title` → "Title", `text` → "One-line description", `headline` → the first row of the table. Any other shape falls through to the existing rules.
- `ContentGroups.Areas["home"].Where` becomes: "The front page: the big photo at the top, the quick links under it, the service cards, Karly's story, the team and communities sections."
- In the editor the nine boxes sort after "Section 9" (keys sort by text). Accepted; the label says where they appear. The existing lede already explains that a blank box hides its text. The title boxes get 2 rows like headings: extend the `Rows` test in `ContentEdit.razor` to `.title` keys that start with `home.quick.` (other `.title` keys keep their size).
- Blank behavior: heading blank: the bar has no visible heading (still labeled for screen readers). Title blank: that link is hidden. Description blank: the title and arrow only.

## 5. Look: Signature

White panel floating over the bottom of the hero, as today, but an index rather than a row of buttons.

```text
┌══════════════════ 3 px gold rule ══════════════════════════════════════════┐
│ HOW CAN WE HELP?                              (12 px caps, hairline below) │
├───────────────────┬───────────────────┬───────────────────┬───────────────┤
│ ──  (gold, 28 px) │ ──                │ ──                │ ──            │
│ Search homes      │ Request a showing │ Request a home …  │ Request the … │
│ Browse homes for… │ Tell us which …   │ Talk with us …    │ Resources …   │
│ ↗                 │ →                 │ →                 │ →             │
└───────────────────┴───────────────────┴───────────────────┴───────────────┘
```

Replace the `.quick` rules in `signature.css` (the four rules under "Quick links", the `.quick` entry in the 760 px rule, the `.quick + .trust-strip` rule and the print entry) with:

```css
/* Quick links (S12b): a white index panel over the bottom of the home hero */
.bdr-signature .quick-links { position: relative; z-index: 3; margin-top: -56px; }
.bdr-signature .hero--text + .quick-links { margin-top: 0; }
.bdr-signature .quick-links__panel { background: var(--white); border-top: 3px solid var(--gold); box-shadow: var(--shadow); }
.bdr-signature .quick-links__title { margin: 0; padding: 16px 32px; border-bottom: 1px solid var(--line); font: 700 12px/1.4 var(--sans); letter-spacing: .2em; text-transform: uppercase; }
.bdr-signature .quick-links__list { list-style: none; margin: 0; padding: 0; display: grid; grid-auto-flow: column; grid-auto-columns: minmax(0, 1fr); }
.bdr-signature .quick-link { position: relative; display: flex; flex-direction: column; align-items: flex-start; padding: 26px 32px 28px; transition: background-color .2s; }
.bdr-signature .quick-link + .quick-link { border-left: 1px solid var(--line); }
.bdr-signature .quick-link::before { content: ""; width: 28px; height: 2px; margin-bottom: 16px; background: var(--gold); transition: width .2s; }
.bdr-signature .quick-link__link { font: 400 1.375rem/1.2 var(--serif); letter-spacing: -.015em; color: var(--green); text-decoration: none; }
.bdr-signature .quick-link__link::after { content: ""; position: absolute; inset: 0; }
.bdr-signature .quick-link__text { margin: 8px 0 0; font-size: 14px; line-height: 1.5; }
.bdr-signature .quick-link__arrow { margin-top: auto; padding-top: 16px; font-size: 18px; line-height: 1; color: var(--green); transition: transform .2s; }
.bdr-signature .quick-link:hover { background: var(--ivory); }
.bdr-signature .quick-link:hover::before { width: 56px; }
.bdr-signature .quick-link:hover .quick-link__arrow { transform: translateX(6px); }
.bdr-signature .quick-link__link:focus-visible { outline: none; }
.bdr-signature .quick-link:has(.quick-link__link:focus-visible) { outline: 3px solid var(--focus); outline-offset: -3px; }
.bdr-signature .quick-links + .trust-strip, .bdr-signature .quick-links + .storm-pointer { margin-top: 40px; }

@media (max-width: 1099px) and (min-width: 761px) {
 .bdr-signature .quick-links__list { grid-auto-flow: row; grid-template-columns: repeat(2, minmax(0, 1fr)); }
 .bdr-signature .quick-link + .quick-link { border-left: 0; }
 .bdr-signature .quick-link:nth-child(even) { border-left: 1px solid var(--line); }
 .bdr-signature .quick-link:nth-child(n+3) { border-top: 1px solid var(--line); }
 .bdr-signature .quick-link:last-child:nth-child(odd) { grid-column: 1 / -1; }
}
/* inside the existing (max-width: 760px) block */
 .bdr-signature .quick-links { margin-top: -48px; }
 .bdr-signature .quick-links__title { padding: 14px 22px; }
 .bdr-signature .quick-links__list { grid-auto-flow: row; grid-template-columns: minmax(0, 1fr); }
 .bdr-signature .quick-link { display: grid; grid-template-columns: minmax(0, 1fr) auto; column-gap: 16px; align-items: center; padding: 18px 22px 20px; }
 .bdr-signature .quick-link + .quick-link { border-left: 0; border-top: 1px solid var(--line); }
 .bdr-signature .quick-link::before { display: none; }
 .bdr-signature .quick-link__link, .bdr-signature .quick-link__text { grid-column: 1; }
 .bdr-signature .quick-link__text { margin-top: 4px; }
 .bdr-signature .quick-link__arrow { grid-column: 2; grid-row: 1 / span 2; margin-top: 0; padding-top: 0; }
/* inside the existing reduced-motion block */
 .bdr-signature .quick-link:hover .quick-link__arrow { transform: none; }
/* print: replace .quick by .quick-links in the existing "display: none" rule */
```

- Tokens only; no new color. Every selector starts with `.bdr-signature` (existing guard).
- The focus ring is drawn inside the cell (`outline-offset: -3px`) so neighbors and the panel edge never clip it. `--focus` on white is 3.9:1.
- Contrast: title `--green` on white 11:1 and on ivory (hover) 10:1; description `--ink` on white 13:1; heading `--ink` on white. The gold rules are decoration only (gold is never text).
- A long title wraps to two lines; `margin-top: auto` on the arrow keeps all arrows on one baseline.
- No hero photograph: the panel sits flush under the text hero (`.hero--text + .quick-links`), replacing the old `quick--flat` class.

## 6. Look: Classic

A quiet band on ivory between the hero and the linen trust strip: dark photo, ivory index, linen line, then the services. No panel, no shadow.

```text
HOW CAN WE HELP?                                     (eyebrow, --accent)

────────────────  ────────────────  ────────────────  ────────────────   (1 px --rule-strong; ink on hover)
Search homes      Request a showing Request a home    Request the
                                    valuation         relocation guide   (Cormorant 500, 1.5rem)
Browse homes …    Tell us which …   Talk with us …    Resources …        (DM Sans .875rem)
↗                 →                 →                 →                  (--accent; shifts 6 px on hover)
```

Add to `site.css` **one contiguous block**, placed after the "Trust strip" rules, using the file's existing line endings, beginning and ending with these exact comment lines:

```css
/* Quick links (S12b): begin. The only addition since the S12 freeze; without this block the file is the frozen S12 file. */
.quick-links { padding-block: 36px 40px; }
.quick-links__title { margin: 0 0 18px; font: 700 .6875rem/1.4 var(--sans); letter-spacing: .19em; text-transform: uppercase; color: var(--accent); }
.quick-links__list { list-style: none; margin: 0; padding: 0; display: grid; grid-template-columns: minmax(0, 1fr); column-gap: var(--gap); }
.quick-link { position: relative; display: grid; grid-template-columns: minmax(0, 1fr) auto; column-gap: 16px; align-items: center; padding: 16px 0 18px; border-top: 1px solid var(--rule-strong); transition: border-color .2s; }
.quick-link__link { grid-column: 1; font: 500 1.5rem/1.15 var(--serif); text-decoration: none; }
.quick-link__link::after { content: ""; position: absolute; inset: 0; }
.quick-link__text { grid-column: 1; margin: 4px 0 0; font-size: .875rem; line-height: 1.5; }
.quick-link__arrow { grid-column: 2; grid-row: 1 / span 2; font-size: 1.125rem; line-height: 1; color: var(--accent); transition: transform .2s; }
.quick-link:hover { border-top-color: var(--ink); }
.quick-link:hover .quick-link__link { text-decoration: underline; text-decoration-thickness: 1px; }
.quick-link:hover .quick-link__arrow { transform: translateX(6px); }
.quick-link__link:focus-visible { outline: none; box-shadow: none; }
.quick-link:has(.quick-link__link:focus-visible) { outline: 3px solid var(--focus); outline-offset: 4px; box-shadow: 0 0 0 2px var(--ink); }
@media (min-width: 40.6875rem) {
 .quick-links { padding-block: 44px 48px; }
 .quick-links__list { grid-template-columns: repeat(2, minmax(0, 1fr)); }
 .quick-link { display: flex; flex-direction: column; align-items: flex-start; padding: 18px 0 22px; }
 .quick-link:last-child:nth-child(odd) { grid-column: 1 / -1; }
 .quick-link__text { margin-top: 6px; }
 .quick-link__arrow { margin-top: auto; padding-top: 14px; }
}
@media (min-width: 64rem) {
 .quick-links__list { grid-template-columns: none; grid-auto-flow: column; grid-auto-columns: minmax(0, 1fr); }
 .quick-link:last-child:nth-child(odd) { grid-column: auto; }
}
@media (prefers-reduced-motion: reduce) { .quick-link:hover .quick-link__arrow { transform: none; } }
@media print { .quick-links { display: none; } }
/* Quick links (S12b): end. */
```

- **Every selector in the block starts with `.quick-link`** (which covers `.quick-links…`). No existing rule is edited, moved or reformatted; no token is added. That is what keeps every other Classic page identical.
- Breakpoints are the ones the services grid already uses (two columns from 40.6875rem, one row from 64rem).
- Focus is Classic's own recipe (3 px `--focus` ring at 4 px plus the 2 px ink ring), drawn around the cell.
- Contrast: title and description `--ink` on ivory (over 14:1); heading and arrow `--accent` on ivory 5.5:1.
- The admin stylesheet loads on top of `site.css`; no admin page emits a `quick-link` class, so admin is unaffected.

## 7. Responsive behavior (both themes)

| Width | Signature | Classic |
| --- | --- | --- |
| 1440 | One row, up to four equal columns with hairline dividers, in the panel (overlap 56 px). Title, description, arrow at the bottom | One row, up to four equal columns, 26 px gaps, each with a top rule |
| 768 | Two by two inside the panel (761 to 1099 px); dividers between the columns and rows | Two by two (from 651 px); each cell keeps its top rule |
| 390 | One column of rows inside the panel (overlap 48 px): title and description on the left, arrow on the right, hairline between rows; the short gold rule is hidden | One column of rows: title and description on the left, arrow on the right, top rule on each |

- Fewer than four items: columns stay equal (auto columns); at the two-column size an odd last item spans the full width.
- Target size: the whole cell is the target. The smallest cell (phone, no description) is about 60 px tall and the full content width, above 44 x 44 px.
- No horizontal scrolling at 320 px: the arrow's 6 px shift stays inside the cell padding (Signature) or the page gutter (Classic).
- Reduced motion: both stylesheets already switch every transition off; the added rule also cancels the arrow's shift, so nothing moves at all.

## 8. Signature hero headline wrap (Signature only)

Cause: `.hero .copy` is capped at 800 px while the home `h1` grows to `6.5vw`. At about 1500 px the first authored line ("Every beautiful day") is wider than 800 px and breaks before "day". The headline is two authored lines (`.hero__line` blocks); each should stay one visual line whenever the page is wide enough.

Fix in `signature.css` (three rules, home hero only; the reference font size is kept):

```css
.bdr-signature .hero--home .copy { max-width: none; }                      /* the 800 px cap no longer squeezes the headline; the lede keeps its own 36rem cap */
.bdr-signature .hero--home h1 { width: fit-content; max-width: 100%; }     /* the box hugs the text, up to the page width */
.bdr-signature .hero--home .hero__line { text-wrap: balance; }             /* when a line must wrap (phones, a longer headline), no single orphan word */
```

- `.hero--page` and `.hero--text` are untouched (their 800 px column stays). Classic is untouched.
- `text-wrap: balance` is ignored by browsers that lack it; they wrap as today.
- The headline now reaches further right, over a lighter part of the scrim. The existing contrast test must pass at 1440 px and additionally at 1920 px. **Only if it fails**, extend the dark part of the gradient for the home hero alone: `.bdr-signature .hero--home::before { background: linear-gradient(90deg, var(--scrim-a), var(--scrim-c) 70%, var(--scrim-b)); }` (existing tokens, stop moved from 58% to 70%), and record that in the slice report.

## 9. Classic guards: what changes and what must not

The owner asked for this Classic change. It is the only exception to T-3, and these are the only guard edits allowed:

1. **`Site_css_is_frozen`**: replace the two constants (byte length and SHA-256) with the values of the new file. Keep the old pair as named constants (`S12Length = 20317`, `S12Sha256 = "e475cdd0145e97338ce2a62c3a0cc81fd228b0b67d0ff06944674c56ef61d80e"`).
2. **New `Site_css_without_the_quick_links_block_is_the_S12_file`**: read `site.css`, remove everything from the "begin" comment line through the "end" comment line including that line's line ending, and assert the remainder has `S12Length` bytes and hashes to `S12Sha256`. This proves no other byte of Classic's stylesheet changed.
3. **New `Every_selector_in_the_quick_links_block_starts_with_quick_link`**: parse the block (including inside its `@media` rules) and assert each selector begins with `.quick-link`.
4. **Golden HTML**: regenerate with `BDR_UPDATE_GOLDEN=1`, then check `git status` for `tests/BeautifulDay.Tests/Fixtures/classic-golden/`: **only `home.html` may be modified.** If any of the other 28 fixtures shows a change, stop and report; do not commit it. The diff of `home.html` must be exactly one inserted `<nav class="quick-links" …>…</nav>` between the hero `</section>` and the next element, nothing else.
5. **Screenshot baseline** (local, `.local/theme-screens/`): capture `BDR_CAPTURE_LOCAL=classic`, `BDR_CAPTURE_NAME=classic-s12b`, then compare `classic-baseline` with `classic-s12b`. Every image except `home-390.png`, `home-768.png` and `home-1440.png` must report at most 0.1% of pixels differing. The three home images are expected to differ in size (the page is taller); view them, then copy those three files over the ones in `classic-baseline`. No other baseline file is replaced.
6. `V3Tests.Home_section_order_is_hero_trust_services_and_closing_when_no_agent_is_public`: classify `quick-links` as `"quick"` and expect it directly after `"hero"`.

Not allowed: editing any existing rule in `site.css`; touching `Hero.razor`, `MainLayout`, `SiteHeader`, `SiteFooter` or any page other than `Home.razor`; regenerating a fixture other than `home.html`; raising a tolerance.

## 10. Tests

Unit and guard (`BeautifulDay.Tests`):

- `QuickLinks` (component tests): no items renders nothing; one `<nav aria-label="Quick links">`; one `<a>` per item; an external item has `rel="noopener noreferrer"`, the hidden destination text and the "↗" arrow; an internal item has "→"; arrows are `aria-hidden`; a blank heading renders no `h2`; a blank description renders no `<p>`.
- Home, Classic and Signature (theory over both themes): with a search address and all three pages live there are four items in the order search, showing, valuation, guide, and the search `href` equals the hero button's; without a search address there is no search item and no link to the search host; unpublishing `/showing` removes only that item; blanking `home.quick.valuation.title` removes only that item; with every title blank there is no `nav.quick-links`.
- Seed: the nine keys exist in `content.json`, are absent from `content-updates.json`, and a second seed run does not overwrite an edited value (existing seeding test pattern).
- Admin: `ContentGroups.Describe` returns the nine labels of section 4 exactly; the Home page editor lists them; saving a new title changes the home page.
- `signature.css`: no selector contains `.quick` followed by anything other than `-link` (the old class is gone); `SignatureHero.razor` contains no `<nav`.
- Class contract test passes with **no** addition to `SignatureTheme.UnusedContractClasses`.
- Section 9 items 1 to 4 and 6.
- Update `ThemeIntegrationTests` line 150 (`.quick a` becomes `.quick-links a`). The search-link equality test and the "nothing but the look changes" test must pass unchanged.

Accessibility (`BeautifulDay.A11y`, both themes unless noted):

- **axe**: zero violations on `/` at 390, 768 and 1440 px in Classic and Signature (the existing theory covers it; confirm it runs with the bar present, with and without a search address).
- **Layout**: at 390 px `.quick-links__list` has one column; at 768 px two; at 1440 px one row with as many columns as items. No horizontal scrolling at 320, 390, 768 and 1440 px. Update the existing Signature check from `.quick` to `.quick-links__list`.
- **Target size**: every `.quick-link` is at least 44 x 44 px at 390 px, and its link's click area (`::after`) covers the cell.
- **Keyboard and focus**: tab order on home is hero buttons, then the quick links in DOM order, then the rest; each quick link shows a 3 px outline on its cell. In the Signature tab-order test map `.quick-link__link` to its `.quick-link` (as it does for `.tile__link`) and replace `.quick` by `.quick-links`. Add the same check for Classic.
- **Reduced motion**: the existing test (no non-zero transition or animation on home) passes in both themes; add: with reduced motion, hovering a quick link leaves the arrow's computed `transform` at `none`.
- **Contrast**: add the pairs of sections 5 and 6 to the numeric contrast unit test (green on white and on ivory, focus on white for Signature; accent on ivory for Classic).
- **Headline wrap** (Signature): at 1440, 1500 and 1920 px each `.hero--home h1 .hero__line` occupies exactly one line box (one client rect per line); at 390 px no line box holds a single word when the line has three or more words. The hero contrast test also runs at 1920 px.
- Evidence screenshots of `/` at 390, 768 and 1440 px in both themes for the slice report.

## 11. Build order

1. `content.json`: the nine keys. `ContentGroups`: labels and the Home page description. Seed and admin tests.
2. `QuickLinks.razor`; component tests.
3. `Home.razor`: build the items and render the component. `SignatureHero.razor`: remove the old `<nav>`.
4. `signature.css`: replace the `.quick` rules (section 5); headline rules (section 8). Signature tests green.
5. `site.css`: add the one block (section 6). Add guards 2 and 3 of section 9 **before** re-pinning, and see guard 2 pass against the old constants; then update guard 1.
6. Regenerate golden fixtures; confirm only `home.html` changed (section 9 item 4). Update the V3 order test and the renamed selectors.
7. Accessibility suite in both themes at the three widths; headline tests.
8. Classic screenshot comparison (section 9 item 5); Signature evidence screenshots.
9. Recapture the two Appearance card pictures (`BDR_CAPTURE_THEME_PREVIEWS=1`) only if the top of the home page in them visibly changed.
10. Slice report: changed files, "no migration", the new `site.css` length and hash, the `git status` of the golden folder, the comparison file, whether the scrim stop was moved, screenshots.

Nothing is committed, pushed or deployed unless the owner asks. Publishing does not change which theme is in use.

## 12. For the owner to decide

1. **Wording.** The four titles and descriptions in section 4 are a starting point. They can be changed at any time under Content > Home page (the nine boxes that start with "Quick links").
2. **Shorter titles.** If the three "Request …" titles feel repetitive, an option is "See a home", "Your home's value" and "Relocating?" with the descriptions carrying the detail. Default: keep the clear wording.
3. **Classic placement.** The bar sits in its own band under the photo rather than overlapping it, to keep Classic's flat look and leave the photo and headline untouched. Say so if an overlapping panel is preferred; it would mean changing the Classic hero as well.

## 13. Acceptance

- Classic home shows the band under the hero at 390, 768 and 1440 px; every other Classic page is identical (28 golden fixtures unchanged, screenshots within 0.1%, `site.css` minus the block equals the S12 file).
- Signature home shows the restyled panel overlapping the hero; `signature.css` has no `.quick` rule left; the headline is two lines at 1440, 1500 and 1920 px.
- Links appear and disappear by the same rules as before (search address configured; page live), plus blank title.
- The nine texts are editable under Content > Home page with the labels of section 4; no migration.
- Zero warnings; unit, integration and accessibility tests pass in both themes at 390, 768 and 1440 px.
