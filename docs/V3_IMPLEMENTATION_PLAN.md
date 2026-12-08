# V3 visual restyle: implementation plan

Written 2026-12-08. Architect's plan for a Sonnet implementer. Source of truth for the look: `docs/BDR-v3/` (`CLAUDE_START_HERE.md`, `home.html`, `style.css`). This plan supersedes the visual parts of `BRAND_AND_UX_DESIGN.md`, `docs/beautiful-day-visual-handoff/`, slice V1 in `BUILD_SLICES.md` and decisions V-1, V-2 (layout only), V-4, V-9, V-13, V-14 in `DESIGN_DECISIONS.md`. It does **not** supersede business rules: hide-when-not-live (`LiveRoutes`, BD 3.2), agent approval gating (S4), no fabricated content, photo provenance (`PHOTO_CREDITS.md`), no inline styles, no script.

Scope notes:

- This site is **single-tenant**. The brief's "tenant resolution / tenant isolation / other tenant themes" wording does not apply here. The multi-tenant listing search (repo `RealEstateMLS`, `search.beautifuldayrealty.com`) is a separate service and is not touched by this work.
- No schema change, no new package, no JavaScript, no deployment. Everything stops at local preview until the owner approves screenshots.
- **Precondition:** slice S4 (Team) is committed and its tests are green. V3 starts from a clean tree. Do not start while `Home.razor`, `Hero.razor`, `site.css` have uncommitted S4 edits.

---

## 1. Phase 0 findings

### 1.1 What exists

| Area | Finding |
| --- | --- |
| Stack | .NET 10 Blazor static SSR, no render modes, no `<script src>` (guard test). One stylesheet `wwwroot/css/site.css` (222 lines) for public pages; `admin.css` is added on admin pages on top of it |
| Routes built | `/`, `/buy`, `/sell`, `/relocate`, `/rentals`, `/contact`, `/home-valuation`, `/showing`, `/relocation-guide`, `/privacy`, `/accessibility`, `/our-team`, `/our-team/{slug}` (S4, in progress), `/not-found`, error page, admin |
| Routes **not** built | `/communities`, `/communities/{slug}` (S5), `/guides`, `/guides/{slug}` (S7). `SitePage` rows exist for `communities` and `guides` but `LiveRoutes.Implemented` excludes them, so they are 404 and never linked |
| Navigation | `SiteNavItems.Header` = Buy, Sell, Relocate, Rentals, Explore, Our Team + a Contact button. `HeaderAsync` drops anything not live; "Explore" resolves to `/communities`, else `/guides`, else is omitted. Mobile uses a native `<details class="site-nav-menu">`; desktop forces it open with `::details-content` |
| Layout | `MainLayout` = `SkipLink`, `SiteHeader`, `<main id="main">`, `SiteFooter`. Footer has brand + `NapBlock`, Services, Company, Follow, legal row |
| Fonts | Already self-hosted in `wwwroot/fonts/`: `cormorant-garamond.woff2` (variable 300–700), `cormorant-garamond-italic.woff2` (variable 300–700), `dm-sans.woff2` (variable 100–1000), with `OFL-CormorantGaramond.txt` and `OFL-DMSans.txt`. `font-display: swap`, `font-synthesis: none`. Total about 114 KB (budget 160 KB). **Nothing to download for V3**; weights 500/600/italic and 400–700 are all inside the variable ranges |
| Logo | `wwwroot/images/BeautifulDayRealty_logo.webp` is byte-identical to `docs/BDR-v3/assets/logo.webp` (checked with `cmp`). No change |
| Media pipeline | `Common/Media.cs`: uploads re-encoded with SkiaSharp to WebP at 480/800/1200/1600/2000 px (never wider than the original), served from `/media/{name}-{w}.webp`; `MediaImage` gives `src`/`srcset`/dimensions; focal point by CSS class (`focal fx-N fy-N`). Stock photos ship in `Data/Seed/photos/` and are loaded once by `PhotoSeeder` (set `photos-1`) with provenance on the `Media` row and in `PHOTO_CREDITS.md`. No AVIF; WebP satisfies the brief |
| Content | `ContentBlock` key/value text (`Data/Seed/content.json`), inserted when missing; wording changes reach existing databases through versioned sets in `content-updates.json` (`content-2`, `content-3` exist), applied only where the stored text still equals the old seed text |
| SEO | `PageHead` (title, description, canonical from `Site:CanonicalOrigin`, noindex policy), one `h1` per page (tested), JSON-LD on agent profiles (`Seo/JsonLdBuilder`). Sitemap and brokerage JSON-LD are S10, not built |
| Forms | **None on public pages yet.** Lead forms are slice S6. `/contact`, `/home-valuation`, `/showing`, `/relocation-guide` are intro + `ContactPanel` only |
| Tests | `tests/BeautifulDay.Tests` (xUnit + AngleSharp over `WebApplicationFactory`): guard, shell, home, V1, team, admin, seeding, production. `tests/BeautifulDay.A11y` (Playwright Chromium + axe): sweeps at 1280 and 375, 320 px and 200 % text reflow, skip link, menu keyboard and no-script, fonts, logo edge, no foreign-origin requests; screenshots go to `%TEMP%/bdr-s2-shots` |

### 1.2 External search URL

- Setting: `SiteSettings.SearchBaseUrl` (admin, Settings, "Listing search"), seeded from `Search:DefaultBaseUrl`.
- Development: **blank** (config and the local database both checked).
- Production config: `https://search.beautifuldayrealty.com`. That host **does not resolve** today (checked 2026-12-08); the search service is not deployed.
- No link builder exists (slice S8). No page currently renders a search link; the hero's first button goes to `/buy` (decision V-8).

**BLOCKER B1.** The hero's first CTA ("Explore properties") cannot be verified against a real search target. Plan (section 3.3): link to the search home when `SearchBaseUrl` is set; otherwise fall back to `/buy` per existing decision V-8. Nothing is invented. Consequence for production: once V3 ships, a set `SearchBaseUrl` becomes a visible link, so launch gate G8 applies for the first time: before any deploy, the address must answer or be cleared in admin.

### 1.3 Reference package gaps

- The brief says "compare to included reference screenshots". **None are in `docs/BDR-v3/`** (only `home.html`, `style.css`, `assets/`). The implementer renders `home.html` locally with Playwright at the five widths to produce the reference images (section 5.2). If the owner's ZIP had screenshots, add them to `docs/BDR-v3/screenshots/`.
- The reference is one page. Internal pages are derived from its tokens (section 3.5).

### 1.4 Conflicts

Each has a recommended default so the build can proceed; items marked **OWNER** need a decision before the work is called finished.

| # | Conflict | Default in this plan |
| --- | --- | --- |
| C1 **OWNER** | Brief's section order includes **communities** and **guides**; neither route nor data exists (S5, S7), and links such as "Explore Houma" would be dead | V3 builds the styling and the markup contract for both sections. They render publicly only when S5/S7 supply published items (and photographs, for communities). Until then the home page shows hero, trust, services, story, agents, closing. Full-order visual acceptance is therefore **blocked on S5 and S7**. Alternative: owner accepts the six-section interim as the V3 release |
| C2 **OWNER** | Desktop nav must be Buy, Sell, **Explore**, Our Team, Let's talk; Explore has no live target | Keep the existing rule (decision V-3, owner-confirmed): Explore is omitted until a community or guide is published. Header today: Buy, Sell, Our Team (once an agent is public), Let's talk. Rejected: pointing Explore at `/relocate` (a relabelled link nobody approved) or at a home-page anchor (the brief forbids demo anchors) |
| C3 | Brief removes Relocate and Rentals from the header | Remove both from `SiteNavItems.Header`. Relocate stays reachable from its service tile and the footer; Rentals from the new rentals line under the tiles and the footer. Same item list at every width |
| C4 **OWNER** | "Three equal agent profiles" and a story naming Karly vs S4: nobody is public until approved in admin, and approval requires a real portrait | Unchanged gates. Story section renders when the broker is public; agent grid when at least two agents are public. With all three approved (portraits were received and approved 2026-12-08) the page matches the reference. On a fresh database both sections are absent. Acceptance screenshots are taken in the approved state |
| C5 | Brief: "if a portrait is missing, use a text-only profile". S4/V-6/V-7: no portrait, no approval, no text-only card | Keep S4's rule; no text-only card is built. All three portraits exist, so the case does not arise. Recorded as a deviation from the brief |
| C6 **OWNER** | Brief: "Sarah contact via brokerage until confirmed". Current seed (`agents.json`, S4 working tree) carries a phone for Sarah marked `phoneVerified: true` | Not a V3 code matter. Owner confirms which is right; if the brief is, untick "verified" on Sarah in admin (her profile then shows only the Connect button) and correct the seed in S4 |
| C7 **OWNER** | Home copy: the reference has new wording for the hero (mandatory per brief) and for most other sections, replacing copy approved under V-1 | Adopt the reference's wording for the whole home page through update set `content-4` (section 3.4). Editor-changed blocks are left alone by design. Internal page copy is untouched |
| C8 | Reference closing CTA is a `tel:` link and the footer shows a phone; `SiteSettings.Phone` is blank and unverified locally, and phone literals are forbidden in Razor | "Let's talk" in the closing band is a `tel:` link when the brokerage phone is filled and verified, otherwise it goes to `/contact`. Footer phone comes from `NapBlock` under the same rule. **Owner action:** enter and verify the brokerage phone in admin |
| C9 | Guard tests pin `site.css` to the old handoff (`docs/beautiful-day-handoff/beautiful-day.css`): identical `:root`, same opening text, colour allow-list, `font-family` count | Re-baseline the guards on `docs/BDR-v3/style.css` (section 5.1). This is the intended effect of "supersedes earlier visual specs" |
| C10 | Reference colours that fail WCAG 2.2 AA when measured: eyebrow `#75614e` on linen `#e8dfd3` = **4.45:1** (needs 4.5); focus ring `#b88947` on ivory = **2.95:1**, on linen = **2.37:1** (needs 3) | Two minimal deviations, both recorded: eyebrow on linen uses `--accent-strong: #6b5846` (5.12:1); the focus ring keeps the reference's 3 px `#b88947` outline and adds a 2 px inner ring in ink on light surfaces. Everything else passes (ink on ivory 14.8, ink on linen 11.9, `#dfcbb2` on ink 10.0, bronze on black 8.4, ink on bronze hover 6.3) |
| C11 | White hero text over a photograph: the reference scrim falls from 93 % at the left edge to 44 % at 58 % of the width. Over a bright pixel, white body text needs about 62 % scrim, large text about 44 % | Photograph requirement (dark or mid-tone left 60 %) plus a measured test (section 5.1). If the chosen photograph fails, change the photograph or its focal point before touching the scrim |
| C12 | Reference mobile header wraps the links; brief requires a disclosure menu | Disclosure menu (section 2.4). Brief wins over `style.css` here, as it says |
| C13 | Reference footer is logo + address only; brief says keep Rentals and Guides in the footer | Keep the existing footer structure (brand + NAP, Services, Company, Follow, legal row), restyled |
| C14 | Reference renders the trust line at 10 px on phones | Followed (in `rem`). Flagged: legal but small; raise to 11 px if the owner prefers |
| C15 | Brief mentions lead forms, analytics consent, tenant isolation tests | Forms arrive with S6; V3 only defines control styling. No analytics snippet exists. Tenant isolation is not applicable. These acceptance lines are reported as "not applicable yet", not as passed |
| C16 | Home section 8 (reviews, "In our clients' words") is not in the V3 order and no reviews exist | Removed from `Home.razor` and its block deleted by `content-4` |

---

## 2. CSS and tokens

### 2.1 Approach

Rewrite `wwwroot/css/site.css` as one V3 stylesheet. **Keep existing class names** wherever a component survives (`.container`, `.section`, `.button`, `.button--secondary`, `.eyebrow`, `.hero`, `.hero--text`, `.hero-image`, `.hero__lede`, `.hero__line`, `.trust-strip`, `.section-intro`, `.tile-grid`, `.tile`, `.tile__media`, `.tile__role`, `.tile__link`, `.split-feature`, `.split-feature__media`, `.closing-band`, `.closing-band__inner`, `.site-header`, `.site-nav-menu`, `.site-nav__link`, `.brand-logo`, `.site-footer*`, `.footer-list`, `.nap*`, `.breadcrumbs`, `.faq*`, `.steps`, `.resource-links`, `.visually-hidden`, `.skip-link`, `.focal`, `.fx-*`, `.fy-*`, `.draft-marker`, `.actions`). The reference's short names (`.wrap`, `.btn`, `.grid`, `.art`) are **not** introduced; their declarations are applied to the existing names. This keeps most tests and all admin pages working.

Renames: `hero--split` → `hero--photo`; `surface-taupe` → `surface-linen` (and `Surface="taupe"` → `"linen"` in callers). New: `surface-ink`, `.link-rule-list`, `.rental-line`, `.site-nav__desktop`.

Delete if `grep` finds no use in `Components/`: `.card`, `.card-grid`, `.split`, `.agent-image`, `--shadow`, `--radius-md`.

All font sizes are written in `rem` (16 px base) so browser text scaling and the 200 % reflow test keep working. Lengths for layout may stay in px as in the reference.

### 2.2 `:root` (exact)

```css
:root {
 /* V3 reference tokens. A guard test requires these seven to equal docs/BDR-v3/style.css. */
 --ink:#242321; --ivory:#faf8f4; --linen:#e8dfd3; --bronze:#b5a18b; --accent:#75614e;
 --serif:'Cormorant Garamond',Georgia,serif; --sans:'DM Sans',Arial,sans-serif;
 /* Literals of the reference, named so that no colour is written outside :root. */
 --black:#000; --white:#fff; --focus:#b88947; --rule:#d6cec3; --rule-strong:#a99b88; --eyebrow-on-dark:#dfcbb2;
 --scrim-1:#101510ed; --scrim-2:#10151070; --scrim-3:#10151010; --scrim-m1:#101510ef; --scrim-m2:#10151055;
 /* Additions needed by the application (not in the reference). */
 --accent-strong:#6b5846; --error:#A12626; --success:#245B38; --border:#807970;
 --container:1240px; --gutter:48px; --gap:26px; --section:90px; --reading:70ch;
 --space-1:.25rem; --space-2:.5rem; --space-3:.75rem; --space-4:1rem; --space-6:1.5rem; --space-8:2rem;
}
@media (max-width:900px) { :root { --gutter:24px; --section:64px; } }
@media (max-width:650px) { :root { --gutter:20px; --section:52px; --gap:30px; } }
```

`.container { width:min(var(--container), calc(100% - 2*var(--gutter))); margin-inline:auto; }` reproduces `.wrap` at all three breakpoints (96/48/40 px total).

Tokens removed from `site.css`: `--silver`, `--taupe`, `--charcoal`, `--heading`, `--muted`, `--text-*`, `--font-heading`, `--font-body`, `--radius-*`, `--shadow`, `--space-12/16/24`, `--bp-*`. `admin.css` uses several of them (`--taupe` ×9, `--muted`, `--white`, `--text-sm`, `--radius-sm`, `--charcoal`, `--silver`, `--text-*`, `--space-16`, `--font-heading`, `--font-body`): **copy those declarations, old values unchanged, into a `:root` block at the top of `admin.css`** so the admin keeps its look. Admin still inherits V3 element defaults (16 px body, heading weight 500, square buttons); run the admin axe tests and look at two admin screens, but do no admin layout work.

### 2.3 Mapping from `style.css`

| Reference rule | Goes to | Notes |
| --- | --- | --- |
| `body` 16px/1.65 sans, ivory, ink | `body` | Replace (was 18 px, `#F8F5EF`, `#292929`) |
| `a` underline offset 5px | `a` | Replace |
| `a:focus-visible` 3px `#b88947`, offset 4px | `:focus-visible { outline:3px solid var(--focus); outline-offset:4px; box-shadow:0 0 0 2px var(--ink); }`; inside `.surface-dark, .surface-ink, .hero--photo, .site-header, .site-footer` the `box-shadow` is `none` | Deviation C10 |
| `.wrap` | `.container` | Replace |
| `header, footer` black/white | `.site-header, .site-footer, .surface-dark` | Keep black; text `--white` |
| `.nav` min-height 96px, flex, gap 24 | `.site-header__inner` | Replace. No bottom border |
| `.nav img` 190px (150px ≤650) | `.site-header .brand-logo, .site-footer .brand-logo` | Replace 168/140/120 px rules |
| `.nav nav` gap 30px, links 14px, no underline | `.site-nav__desktop`, `.site-nav__link` | Replace. Links `inline-flex; align-items:center; min-height:44px`. `[aria-current=page]` underlined (kept) |
| `.btn` padding 15px 25px, min-height 52px, 14px/600, 1px transparent border, colour/background transition .2s | `.button` | Replace. `border-radius:0`. In the header at ≤650: min-height 44px, padding 8px 12px |
| `.dark` | `.button` default (ink background, white text) | |
| `.light` | `.button` inside `.hero--photo, .surface-dark, .surface-ink` (ivory background, ink text) | |
| `.outline` (bronze border, white text) | `.button--secondary` inside the same dark contexts, and the header "Let's talk" | On light surfaces `.button--secondary` is transparent with `--ink` text and a `--accent` border (derived; bronze on ivory is 2.35:1) |
| `.btn:hover` bronze background, ink text | `.button:hover` (every variant) | Replace |
| `.hero` min-height 650 (620 ≤650), flex end, white, gradient + image | `.hero--photo` (section 3.2) | Replaces the split hero entirely |
| `.hero-copy` padding 100px 0 82px (70/55 ≤650) | `.hero--photo .hero__text` | |
| `.eyebrow` 11px/700, .19em, accent | `.eyebrow` (`.6875rem`, `text-transform:uppercase`, `margin:0 0 16px`) | `.surface-linen .eyebrow, .closing-band .eyebrow { color:var(--accent-strong) }`; `.hero--photo .eyebrow, .surface-ink .eyebrow, .surface-dark .eyebrow { color:var(--eyebrow-on-dark) }` |
| `h1,h2,h3` serif 500, 1.06, margin 0 | same | Replace (was 600, 1.08, margin-bottom 1rem). Keep `overflow-wrap:anywhere`. Colour inherits |
| `h1` clamp(52px,6.4vw,94px), -.035em; 52px ≤650 | `h1 { font-size:clamp(3.25rem,6.4vw,5.875rem) }`, `≤650: 3.25rem` | Home hero. Inner-page `h1` uses the `h2` scale (section 3.5) |
| `h2` clamp(38px,4.3vw,64px), -.025em | `h2 { font-size:clamp(2.375rem,4.3vw,4rem) }` | |
| `h3` 32px | `h3 { font-size:2rem }` | |
| (implicit) `em` in headings | keep `em { font-style:normal }` reset and `h1 em, h2 em, h3 em { font-style:italic; font-weight:500 }` | Weight 600 → 500 |
| `.hero-copy > p` 19px, margin 24px 0 30px, max 510px | `.hero--photo .hero__lede` | |
| `.actions` flex, gap 12px, wrap; grid ≤650 | `.actions` | Replace gap 1rem. Keep `.actions:not(:has(a)) { display:none }` |
| `.trust` centred, linen, padding 20px, 12px, .08em, uppercase; 10px ≤650 | `.trust-strip` | Replace |
| `.section` padding-block 90/64/52 | `.section { padding-block:var(--section) }` | Replace all `.section--v1` and `.section + .section` rules with one: adjacent sections on the **same** surface drop the second one's top padding. Remove the `section--v1` class from markup |
| `.grid` 3 columns, gap 26px, margin-top 32px; 1 column gap 30px ≤650 | `.tile-grid` | Three columns from 651 px (was 768). `.tile-grid--four` removed (communities are three tiles in V3) |
| `.art` 4/3, cover | `.tile__media { aspect-ratio:4/3; object-fit:cover; width:100% }` | Real `<img>`, never a background. `.tile__media--portrait { aspect-ratio:4/5 }` (agents; was 3/4). Remove `--tall` and `--wide` |
| `.grid h3` margin-top 20px; `.grid p` margin 8px 0 12px; `.grid a` 14px/600 | `.tile h3`, `.tile p`, `.tile__link` | `.tile__link` is `inline-flex; min-height:44px; align-items:center` |
| `.rental` margin-top 32px, top rule `#d6cec3`, padding-top 20px | `.rental-line` (new), rule `var(--rule)` | |
| `.story` linen, padding 64px 0 (40 ≤650) | `.section.surface-linen.story` | |
| `.split` 1.1fr 1fr, centre, gap 72px (32 ≤900; 1 column gap 30 ≤650) | `.split-feature` | Replace the 1:1 grid. `.split-feature__media { aspect-ratio:5/4 }` (was 4/5) |
| `.portrait` 4/5, max 360px ≤650 | `.tile__media--portrait` on a real photograph | The gradient box is never built |
| `.places` ink background, ivory text | `.surface-ink` (new) | |
| `.guides a` top rule `#a99b88`, padding-top 18px | `.link-rule-list` (new): a 3-column `ul` reusing the grid; links `display:block; border-top:1px solid var(--rule-strong); padding:18px 0 14px; font-size:.875rem; font-weight:600` | |
| `.closing` centred, linen, padding 80px 24px (56/20 ≤650) | `.closing-band` | Replace the black band |
| `footer .nav` padding 24px, 13px | `.site-footer` (`font-size:.8125rem`, grid kept) | |
| `.hero small` ("Illustrative artwork") | not implemented | Placeholder only |
| reduced motion | keep the existing block | |

Kept unchanged apart from token names: skip link, `.visually-hidden`, breadcrumbs, FAQ, steps, resource links, draft marker, focal classes, print block, form control block (`label`, `input`, `select`, `textarea`, `.field`, `.validation-message`, `[aria-invalid]`; `border-radius:0`, 48 px min-height kept). Reading columns keep `max-width:var(--reading)` (70ch, as the brief asks).

### 2.4 Header and mobile menu (no JavaScript)

Zero script, as today. The current desktop layout depends on `::details-content` to force the `<details>` open; a browser without it would show **no navigation** from tablet width up. Replace that with two lists inside one landmark:

```html
<header class="site-header surface-dark">
  <div class="container site-header__inner">
    <a class="brand" href="/" aria-label="Beautiful Day Realty, home"><img class="brand-logo" … width="2000" height="990" alt="Beautiful Day Realty, LLC"></a>
    <nav class="site-nav" aria-label="Primary">
      <ul class="site-nav__list site-nav__desktop"> … <li><a class="site-nav__link" …>Buy</a></li> … <li><a class="button button--secondary" href="/contact">Let’s talk</a></li></ul>
      <details class="site-nav-menu">
        <summary>Menu</summary>
        <ul class="site-nav__list site-nav__panel"> … same items, "Let’s talk" last … </ul>
      </details>
    </nav>
  </div>
</header>
```

- From **48rem** (768 px): `.site-nav__desktop { display:flex; gap:30px }`, `.site-nav-menu { display:none }`. Four links and the button need about 660 px plus gutters, so this fits at 768.
- Below 48rem: `.site-nav__desktop { display:none }`; the row is the logo (150 px) and the **Menu** summary only (fits at 320 px: 150 + about 80 of 280). The panel is absolutely positioned under the header, black, one link per row at `min-height:48px`, with "Let's talk" as a full-width outline button at the end. `display:none` removes the hidden list from the accessibility tree, so links are announced once.
- `summary`: `min-height:44px`, 1 px bronze border, `list-style:none`, text "Menu". Native keyboard behaviour (Enter/Space toggles); works with scripting disabled. Escape-to-close and click-outside are not provided, because they would need script; this is unchanged from today.
- Header: `min-height:96px` desktop; no fixed height on mobile (padding 10 px), so text scaling can grow it.
- Items: `SiteNavItems.Header` = `buy`, `sell`, `explore`, `our-team`; `HeaderAsync` unchanged. Button label "Let's talk" → `/contact` when `contact` is live. The separate `.site-header__contact` copy is removed.
- `App.razor`: preload `fonts/cormorant-garamond.woff2` and `fonts/dm-sans.woff2` on every page; keep the italic preload on `/` only.

---

## 3. Components and pages

### 3.1 File list

| File | Change |
| --- | --- |
| `wwwroot/css/site.css` | Rewritten (section 2) |
| `wwwroot/css/admin.css` | Add the legacy `:root` block (2.2). No other change |
| `Components/App.razor` | Font preloads (2.4) |
| `Common/LiveRoutes.cs` | `SiteNavItems.Header` loses `relocate` and `rentals`. Footer lists unchanged |
| `Common/Media.cs` | `MediaImage.HeroSizes` removed; add `HeroSizesFor(int w, int h)` (3.2) |
| `Common/SearchLinks.cs` (new) | `static string? Home(SiteSettings s)` (3.3) |
| `Components/Layout/SiteHeader.razor`, `SiteNav.razor` | Markup of 2.4. `SiteNav` renders both lists from one `items` collection |
| `Components/Layout/SiteFooter.razor` | Classes only; structure kept |
| `Components/Shared/Hero.razor` | Three variants (3.2). `hero--split` markup deleted |
| `Components/Shared/HeadlineText.razor` | New `Inline` parameter: lines are inline spans separated by a space (for `h2`s such as "A place to call *your own.*"); default keeps block lines |
| `Components/Shared/SectionIntro.razor` | Left-aligned; passes `Inline="true"`; `EmphasiseLastLine` default `true` |
| `Components/Shared/TrustStrip.razor` | `surface-linen` |
| `Components/Shared/ImageTile.razor` | Ratios `"4/3"` (default) and `"4/5"` (portrait). Link is always `.tile__link` with a trailing `<span aria-hidden="true"> →</span>`. Remove `Centered`, `AsButton`. `Sizes` default `(min-width: 40.6875rem) 33vw, 100vw` |
| `Components/Shared/TileGrid.razor` | Remove `Four` |
| `Components/Shared/AgentCard.razor` | `Ratio="4/5"`, left-aligned, link "Meet {first name} →" |
| `Components/Shared/ClosingBand.razor` | `surface-linen`; heading through `HeadlineText Inline` with italic last line; optional `Eyebrow` |
| `Components/Shared/ContentSection.razor` | `Surface` values `linen` and `ink`; remove `section--v1`; `Intro` keeps using `SectionIntro` |
| `Components/Shared/ContactPanel.razor` | `surface-linen` |
| `Components/Shared/Cta.razor` | Optional `Arrow` parameter appending `<span aria-hidden="true"> →</span>` |
| `Components/Pages/Home.razor` | Section 3.3 |
| `Components/Pages/OurTeam.razor`, `AgentProfile.razor` | Section 3.5 |
| `Components/Pages/Buy.razor`, `Sell.razor`, `Relocate.razor`, `Rentals.razor`, `Contact.razor`, `HomeValuation.razor`, `Showing.razor`, `RelocationGuide.razor`, `Privacy.razor`, `Accessibility.razor`, `NotFound.razor`, `Error.razor` | `Surface="taupe"` → `"linen"` only. Copy, routes, CTAs and SEO untouched |
| `Data/Seed/content.json`, `content-updates.json` | Section 3.4 |
| `Data/Seed/photos.json`, `Data/PhotoSeeder.cs`, `Data/Seed/photos/` | Section 4.3, only once a hero photograph is approved |
| `docs/PHOTO_CREDITS.md`, `docs/DESIGN_DECISIONS.md`, `docs/BUILD_SLICES.md` | Slots and ledger (4); a "V3" decision block recording C1–C16 as decided; S5 and S7 amended (3.6) |

Not touched: entities, migrations, `Program.cs`, admin components, `Seo/`, endpoints, settings files, anything in `RealEstateMLS`.

### 3.2 `Hero.razor`

One component, variant chosen by parameters:

1. **`hero--photo hero--home`** (home; `Size="Large"` and an image): full-bleed.
   ```html
   <section class="hero hero--photo hero--home">
     <img class="hero-image [focal fx-N fy-N]" src srcset sizes width height alt loading="eager" fetchpriority="high">
     <div class="container hero__text"> eyebrow, h1 (block lines, last italic), .hero__lede, .actions </div>
   </section>
   ```
   CSS: section `position:relative; display:flex; align-items:flex-end; min-height:650px` (620 px ≤650), `color:var(--white)`, `background:var(--ink)` (shown while the image loads). Image `position:absolute; inset:0; width:100%; height:100%; object-fit:cover; object-position:center` (≤650: `62% center` unless a focal class is present). Scrim on `::before`, `inset:0`, `linear-gradient(90deg,var(--scrim-1),var(--scrim-2) 58%,var(--scrim-3))`; ≤650 `linear-gradient(0deg,var(--scrim-m1),var(--scrim-m2))`. Text wrapper `position:relative`. This is the only gradient on the site.
   `sizes`: the image is height-bound on narrow screens, so `HeroSizesFor(w,h)` returns `max(100vw, {ceil(650*w/h)}px)` (a 3:2 photo gives `max(100vw, 975px)`), which stops phones picking a file too small for a 620 px tall crop.
2. **`hero--photo hero--page`** (inner page with a hero image chosen in admin): same markup; `min-height:340px` (280 px ≤650), text padding 56/40 px, `h1` on the `h2` scale. This is the brief's "compact photographic page intro where approved".
3. **`hero--text`** (no image): ivory, `container` + `.reading`, `h1` on the `h2` scale, padding `var(--section)` top and 40 px bottom. Never a placeholder.

The photograph keeps its `Media` alt text (it is content). Home with no hero image falls to variant 3 and gate G9 stays open, as now.

### 3.3 `Home.razor`: order, keys, gating

| # | Section (reference) | Markup | Content keys | Renders when |
| --- | --- | --- | --- | --- |
| 1 | Hero | `Hero Size="Large"`. CTA 1 "Explore properties": `SearchLinks.Home(settings)` not null → `ExternalLink Class="button"` with `<span aria-hidden="true"> ↗</span>` and destination "property search"; null → `Cta Href="/buy"` with the same label and no arrow (V-8). CTA 2: `<Cta Href="/our-team" Secondary="true">Meet our team</Cta>` | `home.1.eyebrow`, `home.1.headline`, `home.1.body` | Always. CTA 2 appears once `/our-team` is live |
| 2 | Trust strip | `TrustStrip` | `home.2.line` | Line not blank |
| 3 | Services | `section.section > .container`: `SectionIntro`, `TileGrid` of three `ImageTile Ratio="4/3"`, then `p.rental-line` "{text} <a href="/rentals">{link} →</a>" | `home.3.eyebrow` (new), `home.3.headline`, `home.3.{buy,sell,relocate}.{title,text,link}`, `home.3.rentals.text` (new), `home.3.rentals.link` (new) | A tile needs its page live and a photograph (V-6, unchanged). Rentals line needs `/rentals` live and both blocks |
| 4 | Broker story | `section.section.surface-linen.story > .container > .split-feature`: photograph left (`split-feature__media`, 5/4, lazy, `sizes="(min-width: 40.6875rem) 50vw, 100vw"`), right: eyebrow, `h2` (block lines, last italic), body, `<Cta Href="/our-team" Arrow="true">Get to know us</Cta>` | `home.4.eyebrow`, `home.4.headline`, `home.4.body` | `Snap.Broker` is public (unchanged). Photograph = her `FeaturePortrait()` |
| 5 | Agents | `section.section > .container`: `SectionIntro`, `TileGrid` of `AgentCard` | `home.5.eyebrow`, `home.5.headline` | At least two public agents (unchanged) |
| 6 | Communities | `section.surface-ink > .container.section`: `SectionIntro`, `TileGrid` of three `ImageTile Ratio="4/3"` (Houma, Thibodaux, "Bayou living" → `/communities`) | `home.6.eyebrow` (new), `home.6.headline` | Built by S5 (3.6). Until then: text-only draft (eyebrow + heading on the ink band) when `Content:ShowDrafts` is on, nothing otherwise |
| 7 | Guides | `section.section > .container`: `SectionIntro`, `ul.tile-grid.link-rule-list` of up to three guide links with arrows | `home.7.eyebrow` (new), `home.7.headline` | Built by S7. Draft rule as section 6. No card photographs |
| 8 | Closing | `ClosingBand`; button "Let's talk": `tel:` (via `Phone.TelHref`) when `Settings.PhoneVerified` and `Phone` filled, else `Cta Href="/contact"`; arrow span | `home.9.headline`, `home.9.body` | Always |

`SearchLinks.Home`: returns null when `SearchBaseUrl` is blank or fails `SettingsValidator.IsHttpsOrigin`; otherwise `{base}/`, or `{base}/?account={Uri.EscapeDataString(key)}` when `SearchAccountKey` is filled (contract section 2 and vector 1). No `returnUrl`; S8 replaces this helper with the full builder.

Button labels stay in Razor (as today); only the blocks above are content.

### 3.4 Copy: `content.json` and update set `content-4`

`content.json` takes the new values (fresh databases). `content-updates.json` gets set `content-4` with these changes (`from` is the current seed text exactly):

| Key | From | To |
| --- | --- | --- |
| `home.1.headline` | `Every beautiful\nday begins\nwith home.` | `Every beautiful day\nbegins with home.` |
| `home.1.body` | `Local knowledge. Personal guidance. A real estate experience centered around you.` | `Local expertise. Genuine connections. A place to call your own.` |
| `home.3.headline` | `Your next chapter starts here.` | `A place to call\nyour own.` |
| `home.3.buy.title` / `.text` | `Buying a Home` / `Find a place that feels like home.` | `Buying a home` / `Find a place that feels like you.` |
| `home.3.sell.title` | `Selling Your Home` | `Selling your home` |
| `home.3.relocate.title` / `.text` | `Relocating Here` / `Get to know South Louisiana.` | `Relocating here` / `Discover life in South Louisiana.` |
| `home.3.{buy,sell,relocate}.link` | `Explore Buying` / `Explore Selling` / `Explore Relocation` | `Explore buying` / `Explore selling` / `Explore relocation` |
| `home.4.eyebrow` | `Meet your local broker` | `Real estate. Real relationships.` |
| `home.4.headline` | `Meet Karly Rodrigue` | `Locally owned.\nPersonally invested.` |
| `home.5.body` | `Meet the local professionals behind Beautiful Day Realty.` | delete |
| `home.6.headline` | `Life in South Louisiana` | `Life along\nthe bayou.` |
| `home.6.body` | (current text) | delete |
| `home.7.headline` | `Good to know before you move` | `Good to know\nbefore you move.` |
| `home.7.body` | (current text) | delete |
| `home.8.headline` | `In our clients’ words` | delete |
| `home.9.headline` | `Let’s talk about what comes next.` | `Your next chapter\nstarts here.` |
| `home.9.body` | `You don’t have to have everything figured out. Start with a conversation.` | `Whatever your real estate goals, we’d love to help you get there.` |

New keys (inserted by the normal seeder): `home.3.eyebrow` = `Your next chapter`; `home.3.rentals.text` = `Planning a shorter stay?`; `home.3.rentals.link` = `Explore short-term rentals`; `home.6.eyebrow` = `The place we call home`; `home.7.eyebrow` = `Local knowledge`.

Unchanged: `home.1.eyebrow`, `home.2.line` (CSS upper-cases it), `home.4.body`, `home.5.eyebrow`, `home.5.headline`, every non-home key, every page title and meta description.

### 3.5 Internal pages

No copy, route, CTA target or SEO change. All inherit header, footer, type, buttons, surfaces and the closing band.

| Page | Treatment |
| --- | --- |
| `/buy`, `/sell`, `/relocate`, `/rentals` | Breadcrumbs on ivory; `Hero` variant 2 when the page has a hero photograph (slots I1–I4, optional), variant 3 otherwise; body sections alternate ivory and linen; text in a 70ch column; steps, FAQ and resource links keep their components with hairlines in `--rule`; `ClosingBand` in linen where the page has one |
| `/contact`, `/home-valuation`, `/showing`, `/relocation-guide` | Variant 3 intro; `ContactPanel` on linen. Form controls are styled now (labelled, square, 48 px, visible error state) and get used by S6 |
| `/our-team` | Breadcrumbs; intro as `SectionIntro Level="1"` left-aligned; `TileGrid` of `AgentCard` at 4/5; closing band |
| `/our-team/{slug}` | `.split-feature` with the portrait at **4/5** (modifier `split-feature--portrait`; the 5/4 frame is for the home story only), name `h1` on the `h2` scale, role, bio in 70ch, phone, Connect button; areas section on linen |
| `/privacy`, `/accessibility`, 404, error | Variant 3 intro, 70ch body |
| Admin | Not restyled (2.2) |

### 3.6 Amendments to later slices (record in `BUILD_SLICES.md`)

- **S5 Communities**: home section 6 is the ink band with **three** 4/3 tiles: published Houma and Thibodaux, plus a region tile "Bayou living" linking to `/communities` ("Explore the region"). Replaces the V1 four-tile grid. A tile needs its photograph (slots C1, C3, C0 in section 4). Other communities stay reachable from `/communities`. "Explore" in the header appears with the first published community.
- **S7 Guides**: home section 7 is three text links with a top rule, not image cards; guide card photographs (G1–G6) are no longer needed for the home page.
- **S8 Search**: `SearchLinks.Home` is replaced by the contract builder; the hero CTA keeps its label "Explore properties".

---

## 4. Photography manifest

Rules: `PHOTO_CREDITS.md` (Unsplash or Pexels licence only for stock; no people; never presented as a listing; provenance on the `Media` row and in the ledger; agents never stock). V3 adds: no SVG or tinted box ever ships; a place-named slot must be a photograph its source page locates in that place; the hero photograph is not reused elsewhere.

### 4.1 Slots

| Slot | Where | Frame | Requirement | In the repository / on hand | Status |
| --- | --- | --- | --- | --- | --- |
| **H1** | Home hero | Full bleed, 650 px tall desktop (about 3:1 at 1920), 620 px tall phone (upright crop around 62 % from the left) | Landscape, at least 2400 px wide. Acadian or raised cottage with a mature live oak, warm natural light. House in the **right** half; left 60 % calm and dark or mid-tone (foliage, lawn, shade), no bright sky behind the text. No people, house number or sign | `H1-home-hero-porch.jpg` (Pexels, Courtney Sargent, 2700 × 1800): a tight, centred porch front with no oak and no negative space; it was chosen for the split hero and would put the door behind the headline | **BLOCKED.** New photograph needed, with owner approval of the choice and download |
| **S1** | Tile "Buying a home" | 4:3 | Welcoming home entrance | `S1-buying-porch-steps.jpg` (Unsplash, Gower Brown, 1602 × 2400, New Orleans) | **Available, crop check.** Upright source cropped to 4:3 keeps under half its height; set a focal point and review. Replace if the steps or porch are lost |
| **S2** | Tile "Selling your home" | 4:3 | Warm interior | `S2-selling-kitchen.jpg` (Unsplash, Ronnie George, 2400 × 1600, Baton Rouge) | **Available** |
| **S3** | Tile "Relocating here" | 4:3 | Bayou waterfront | `S3-relocating-cypress.jpg` (Unsplash, Kyle Glenn, 1600 × 2400, Lafayette) | **Available, crop check** (upright source) |
| **K1** | Broker story | 5:4 landscape, about 612 px wide at desktop (1224 px for 2× screens) | Authentic photograph of Karly, or an approved architectural porch photograph until one is supplied | Owner-supplied, outside the repository (`.local/portraits/`, uploaded through admin): headshot 960 × 960 (sharp at 1×, soft at 2×, city background); fishing photographs 1284 × 2407 and 1932 × 2576 (upright; a 5:4 crop keeps under half the height). Fallback on hand: the retired hero porch photograph, already licensed | **Available with a quality caveat.** Owner picks which photograph fills the story frame; a landscape portrait would suit it best. Depends on S4 approval |
| **P1–P3** | Agent tiles and profiles | 4:5 | Real portraits only | Owner-supplied and approved 2026-12-08: Karly 960 × 960, Angela 2273 × 2576, Sarah 1717 × 2576 (two) | **Available**, pending upload and approval in admin (S4). 4:5 instead of S4's 3:4 crops a little more width; check focal points |
| **C1** | Community tile Houma | 4:3 | Photograph located in Houma by its source | None | **BLOCKED** (and on S5) |
| **C3** | Community tile Thibodaux | 4:3 | Located in Thibodaux or on Bayou Lafourche there | None | **BLOCKED** (and on S5) |
| **C0** | Community tile "Bayou living" | 4:3 | Regional bayou scene, distinct from S3 and H1; alt text regional unless the source names a place | None (S3 is already used on the Relocating tile) | **BLOCKED** (and on S5) |
| G1–G6 | Guides on home | none | V3 uses text links | n/a | Not needed for V3 |
| I1–I4 | Inner page intros | Full bleed, 340 px tall | Optional | None | Optional; pages use the text intro |
| O1 | Social image (S10) | 1200 × 630 | Crop of the new H1 | n/a | Follows H1 |

Summary: **four slots are blocked** (H1, C1, C3, C0). H1 blocks visual acceptance of V3 itself. C1/C3/C0 block the communities band, which is also blocked on S5. Located Houma and Thibodaux photographs are scarce on Unsplash and Pexels; expect to need the owner's own or commissioned photographs there. Nothing is downloaded or bought without the owner's approval.

### 4.2 Manifest record

`PHOTO_CREDITS.md` stays the asset manifest. Changes: rewrite the Slots table to the frames above (H1 full bleed, S1–S3 4:3, K1 5:4, P1–P3 4:5, C0 added, C2 and C4 marked "community page only", G1–G6 marked "not on home"); add an **Approved by / date** column to the ledger (the brief asks for approval to be recorded); mark the current H1 row "Retired from the hero (V3)" when its replacement lands.

### 4.3 Seeding the new hero (after approval)

- Save the file as `Data/Seed/photos/H1-{short-name}.jpg` (2400 to 2700 px wide, the range the existing seed-photo test allows; JPEG q85, metadata stripped), with a `photos.json` entry and a ledger row.
- `photos.json` entries gain optional `"set"` (default `photos-1`) and `"replaces"` (a source URL). `PhotoSeeder` processes each set once, by its own `SeedSet` marker. For set `photos-2`, slot H1: assign the new media to `home.HeroMediaId` when it is null **or** still points at the media whose `SourceUrl` equals `replaces`; never when an editor chose something else. The old file and `Media` row stay (it remains available as the K1 fallback).
- The largest derivative stays 2000 px, enough for a 1920 px viewport; no pipeline change.

---

## 5. Tests and acceptance

### 5.1 Unit and integration tests (`tests/BeautifulDay.Tests`)

| File | Change |
| --- | --- |
| `GuardTests.cs` | **Replace** `Site_css_root_tokens_equal_the_handoff` with: the seven reference tokens (`--ink`, `--ivory`, `--linen`, `--bronze`, `--accent`, `--serif`, `--sans`) in `site.css` equal those parsed from `docs/BDR-v3/style.css`. **Delete** `Site_css_starts_with_the_handoff…`. **Tighten** the colour guard: no colour literal at all outside `:root` in `site.css`. **Replace** the `font-family` count with: `font-family` appears only in the three `@font-face` rules; all other uses are `var(--serif)` / `var(--sans)`. Add: logo equals `docs/BDR-v3/assets/logo.webp` byte for byte; `site.css` contains no `url(` other than fonts and no `.svg`; `wwwroot` contains no `.svg`. Keep everything else (no inline style, no script, phone and address literals, fonts budget) |
| `V1Tests.cs` → rename `V3Tests.cs` | Hero: `section.hero--photo.hero--home` with one eager, high-priority image with alt, dimensions, `srcset` and `sizes` starting `max(100vw,`; `h1` text "Every beautiful day begins with home." in **two** line spans, the second inside `em`; eyebrow and lede text; buttons: with `SearchBaseUrl` blank `["Explore properties>/buy"]` on a fresh database and plus `"Meet our team>/our-team"` once an agent is public; with it set, first href is `{base}/` and carries the hidden "external site" text. Trust strip follows the hero. Three tiles with sentence-case titles, 4:3 class, lazy images. Rentals line links `/rentals` and disappears when Rentals is unpublished. Section order test over `main > *` for the fully approved state: hero, trust, services, story, agents, closing. Closing band is `surface-linen`, "Let's talk" is `/contact` with no verified phone and `tel:` with one. Header: links exactly Buy, Sell (plus Our Team when live; Explore under `AllLiveSiteFactory`), no Relocate or Rentals, one "Let's talk" per list. Footer test unchanged. Missing-photo tests: `hero--split` → `hero--photo`. Seed tests: add `content-4` (applies once; edited block untouched; deletes only unchanged blocks). Photo tests: file count and slot list follow `photos.json` instead of the literal 4 |
| `V1HeaderRuleTests` | Expected lists lose Relocate and Rentals |
| `ComponentTests.cs` | Hero with image → `hero--photo`; `HeadlineText Inline`; closing band → `surface-linen` |
| `ShellTests.cs` | Nav labels in both lists; dead-link sweep unchanged (it must stay green: no link to `/communities` or `/guides`) |
| `HomePageTests.cs` | Add the upright Cormorant preload |
| `TeamTests.cs`, `AdminTeamTests.cs` | Home tile counts unchanged (3 and 6); card link is `.tile__link` "Meet Karly"; `No_name_appears…` unchanged and must stay green |
| `AdminEditorTests.cs`, `ProductionAdminTests.cs` | `.hero--split` → `.hero--photo`; `img.hero-image` kept |
| `CorePagesTests.cs` | Header no longer links `/rentals`; assert the footer and the rentals line instead |
| New `SearchLinksTests` | blank → null; `https://search.example.com` → `https://search.example.com/`; with account key → `/?account=…`; non-https or with a path → null |

### 5.2 Browser tests and screenshot evidence (`tests/BeautifulDay.A11y`)

Existing tests updated: menu keyboard order (skip link, logo, Menu; no separate Contact button), desktop test asserts `.site-nav__desktop` visible and `details` hidden at 1280 **and 768**, fonts test checks `500 32px "Cormorant Garamond"`, `italic 500 32px "Cormorant Garamond"`, `400 16px "DM Sans"`, `600 14px "DM Sans"`. Axe sweeps stay at 1280 and 375 with the menu open.

New tests:

1. **Hero contrast** (C11): open `/` at 1920, 1440, 768, 390, 320; record the bounding boxes of the eyebrow, each `h1` line, the lede and the outline button; hide the text with an injected style (`.hero__text{visibility:hidden}`); screenshot the hero; with SkiaSharp take the lightest 1 % of pixels in each box and require contrast with white (or `#dfcbb2` for the eyebrow) of at least 4.5, or 3 for the `h1`. Runs against the real seeded hero photograph.
2. **Focus ring**: computed outline is 3 px on a nav link, a tile link and a button; light-surface elements also have the ink box-shadow.
3. **Target size**: every `a` and `summary` in header, hero, tiles, closing band and footer is at least 44 px tall at 390 (24 px is the WCAG minimum; 44 is the brief's).
4. **`V3EvidenceTests`** (the acceptance capture). Base URL is `BDR_BASE_URL` when set (the local dev server with real portraits), otherwise the test server. Output folder `.local/v3-screens/` (git-ignored). For each of 1920×1080, 1440×900, 768×1024, 390×844, 320×568:
   - load `/`, wait for `document.fonts.ready`, scroll to the bottom and back so lazy images load;
   - assert `scrollWidth <= clientWidth`; every `img` has `complete && naturalWidth > 0`; no console error, page error or failed request; no request to another origin;
   - save `home-{w}-fold.png` (viewport) and `home-{w}-full.png` (full page);
   - at 390 also `home-390-menu-open.png`.
   Then the same two shots of `docs/BDR-v3/home.html` opened by `file://` as `ref-{w}-fold.png` / `ref-{w}-full.png`, and full-page shots at 1440 and 390 of `/buy`, `/sell`, `/contact`, `/our-team`, one profile, and `/does-not-exist`.

### 5.3 Acceptance procedure

1. `dotnet build` and both test projects green.
2. Local database in the approved state: portraits uploaded and the three agents approved in admin (S4 steps), brokerage phone entered and verified if the owner has confirmed it, hero photograph in place.
3. Run the site locally and `V3EvidenceTests` with `BDR_BASE_URL=https://localhost:7101`.
4. Compare each `home-*` with its `ref-*` side by side: header height and logo width, hero overlay direction and text position, two-line `h1` with the italic second line at 1440 and 1920, two CTAs, trust strip, three-column grids and 26 px gaps, 1.1:1 story, linen closing band, black footer, stacking at 390 and 320. Expected differences: real photographs and fonts, disclosure menu below 768, fuller footer, and (until S5/S7) no communities or guides sections.
5. Manual keyboard pass: skip link, menu open and close, every link and button reachable with a visible ring, no trap.
6. Report: changed files, test results, screenshot paths, every blocked slot and deviation C1–C16. **Do not describe the result as a visual match or as WCAG-conformant beyond what these checks measured. Do not deploy.**

### 5.4 Build order

1. Confirm S4 is committed and green. Create a branch.
2. `site.css` tokens, base elements, buttons, container, sections, surfaces; move legacy tokens to `admin.css`. Rename `surface-taupe` → `surface-linen` in Razor. Re-baseline `GuardTests`. Build; expect layout tests to fail until later steps.
3. Header and navigation (2.4), `SiteNavItems.Header`, `App.razor` preloads; update shell, header-rule and menu tests.
4. `Hero.razor` three variants, `MediaImage.HeroSizesFor`; update hero tests everywhere.
5. `HeadlineText Inline`, `SectionIntro`, `TrustStrip`, `ImageTile`, `TileGrid`, `AgentCard`, `Cta Arrow`, `ClosingBand`, `ContentSection`, `ContactPanel`.
6. `SearchLinks` and its tests.
7. `Home.razor` (3.3), `content.json` and `content-4` (3.4); home, seed and team tests.
8. Internal pages (3.5): team page, profile, the rest; footer restyle; print block check.
9. New browser tests (5.2 items 1–3) and `V3EvidenceTests`; render the reference shots.
10. Photography: propose two or three H1 candidates (Unsplash or Pexels page URLs, with the licence line) to the owner; on approval add the file, `photos-2` seeding (4.3), ledger row. Set focal points for S1, S3 and the portraits; replace S1/S3 if the 4:3 crop fails.
11. Update `PHOTO_CREDITS.md`, `DESIGN_DECISIONS.md` (V3 block), `BUILD_SLICES.md` (3.6).
12. Run the acceptance procedure (5.3) and report. Stop there.

Steps 2–9 and 11 do not depend on any owner decision. Step 10 needs the owner. Sections 6 and 7 of the home page follow in S5 and S7.

---

## 6. Open items for the owner

Blockers:

- **B1** Search service address does not answer; the hero's first button falls back to `/buy` until it does. Before any deploy, the production setting must answer or be cleared (G8).
- **B2** Hero photograph (H1): none on hand meets the V3 brief. Needs selection and approval.
- **B3** Communities and guides sections need slices S5 and S7, and located photographs of Houma and Thibodaux plus a distinct bayou scene (C1, C3, C0).
- **B4** No reference screenshots were in the package; lead forms do not exist yet (S6), so form and search-target acceptance lines cannot be evidenced now.

Decisions (defaults in section 1.4): C1 interim six-section home page; C2 Explore hidden until it has a target; C4 story and agent sections only once approved in admin; C6 Sarah's phone; C7 new home copy; K1 which photograph of Karly fills the story frame; C8 confirm the brokerage phone; C10 two small colour deviations for contrast; C14 trust line size on phones.
