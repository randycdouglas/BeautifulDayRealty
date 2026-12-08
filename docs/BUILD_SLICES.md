# Build slices: BeautifulDayRealty (brokerage website)

Revised 2026-12-08 after the approved creative handoff. The earlier slice list (S0, A1, B1–B12) is replaced by S0–S11 below; nothing had been built.

Ordered vertical slices for the implementer (Sonnet), built **one at a time**. Read, in this order: `ARCHITECTURE.md`, `BROKERAGE_SITE_DESIGN.md` (BD), `beautiful-day-handoff/DESIGN_SPEC.md` ("the spec") with its CSS, and for S8 `contracts/SEARCH_URL_CONTRACT.md`. `DESIGN_DECISIONS.md` explains why the docs say what they say. `BRAND_AND_UX_DESIGN.md` is superseded; do not build from it. If a slice needs a decision those documents do not make, stop and ask the architect.

## Rules for every slice

- Done means: the solution builds with zero warnings, all tests pass, any schema change has an EF migration, development startup migrates and seeds cleanly on an empty LocalDB, and each acceptance criterion is demonstrated (test, or manual check noted in the slice report).
- Stay inside the slice. No speculative features. **No package beyond those named in `ARCHITECTURE.md` section 2 and 6**; needing one is a stop-and-ask.
- **Static SSR only.** No `@rendermode`, no `blazor.web.js`, no JavaScript file.
- **The handoff folder is read-only.** Its tokens are copied, never changed; new CSS uses the tokens (no new colours, font families or raw hex values outside the `:root` block and the handoff's own focus rule).
- **The logo file is never modified or regenerated.** It appears only on black.
- **Copy comes from the spec**, word for word, as seed data. Do not write marketing copy. Do not add statistics, testimonials, phone numbers, emails, hours, licence numbers or credentials that are not in the seed files.
- Blank data hides its element; a target that is not live hides its link (BD 3.2).
- From S1 on, every new public route joins the axe sweep (zero violations) and the one-`h1` / ordered-headings test.
- Do not commit, push or deploy unless the owner asks. Network downloads (fonts in S0, the Playwright browser in S1) are named in the slice; ask before any other.
- End each slice with a short report: what was built, how each criterion was verified, anything deferred.

## Order

`S0` scaffold and handoff assets → `S1` design system, shell and settings → `S2` core public pages → `S3` admin → `S4` team → `S5` communities → `S6` lead capture → `S7` guides → `S8` search links → `S9` site notice → `S10` SEO, hardening and publish package. `S11` (newsletter) is optional and waits on the owner. Deployment is not a slice; it happens only on the owner's instruction after S10.

Dependency on the other repository: none to build. S8's end-to-end check needs the search service running; every other S8 criterion is tested against the contract vectors.

| Old id | Now |
| --- | --- |
| S0 | S0 |
| A1 brand assets | Removed (logo is used unchanged); fonts move to S0 |
| B1 | S1 |
| B2 | S3 |
| B3 | S2 (stats and `/reviews` removed) |
| B4, B5 | S4, S5 |
| B6 | S6 |
| B9 | S7 |
| B10 | S9 (market notes removed) |
| B7 | S10 |
| B8 | S8 (quick search, chips removed) |
| B11 featured listings | Removed |
| B12 | S11 |

---

## S0. Repository scaffold and handoff assets

The repository already exists at `C:\Users\rdouglas\source\repos\BeautifulDayRealty` with `git init` done, remote `origin` set to `https://github.com/randycdouglas/BeautifulDayRealty.git`, branch `main`, no commits, and `docs/` and `assets/` in place. .NET SDK 10.0.401 and LocalDB `MSSQLLocalDB` are installed. Do not move or edit anything under `docs/`.

Scope:

1. Root files: `.gitignore` (standard .NET, plus `App_Data/`), `.gitattributes` (`* text=auto`; `*.webp`, `*.woff2`, `*.jpg`, `*.png` binary), `global.json` (SDK `10.0.100`, `rollForward: latestFeature`), `Directory.Build.props` (`net10.0`, `Nullable`, `ImplicitUsings`, `TreatWarningsAsErrors`), `BeautifulDayRealty.slnx`.
2. `src/BeautifulDay.Web`: `dotnet new blazor --interactivity None --empty`. Remove the `blazor.web.js` script tag from `App.razor`. `lang="en"` on `<html>`. Launch profile `https://localhost:7101`. User-secrets id. `appsettings.json` with `ConnectionStrings:Default` (LocalDB database `BeautifulDay`), `Site:CanonicalOrigin` (`https://localhost:7101` in `appsettings.Development.json`, `https://www.beautifuldayrealty.com` in `appsettings.Production.json`) and `Search:DefaultBaseUrl` (blank in Development, `https://search.beautifuldayrealty.com` in Production). No EF, no Identity yet. `/healthz` through `MapHealthChecks`.
3. Handoff assets, copied (not moved) from `docs/beautiful-day-handoff/`:

   | From | To |
   | --- | --- |
   | `BeautifulDayRealty_logo.webp` | `src/BeautifulDay.Web/wwwroot/images/BeautifulDayRealty_logo.webp` |
   | `beautiful-day.css` | `src/BeautifulDay.Web/wwwroot/css/site.css` |
   | `agents.json` | `src/BeautifulDay.Web/Data/Seed/agents.json` (marked `EmbeddedResource`; not used until S4) |
   | `brokerage.schema.template.json` | `tests/BeautifulDay.Tests/Fixtures/brokerage.schema.template.json` (copied to the test output directory; not used until S10) |

   Remove the template's default `app.css` and any other template styling.
4. Fonts, per `ARCHITECTURE.md` 1.2: obtain `cormorant-garamond.woff2` and `dm-sans.woff2` (variable, upright, Latin subset) and both `OFL` texts into `src/BeautifulDay.Web/wwwroot/fonts/`. In `site.css` change only: the two `@font-face` `font-weight` ranges, to match the files; and add `html { font-synthesis-weight: none; }`. If variable files cannot be obtained, use the static-file fallback in `ARCHITECTURE.md` 1.2 and say so in the report.
5. Placeholder home page (`/`), replaced in S1/S2, built only from handoff classes: a `header.site-header.surface-dark` containing the logo image (`class="brand-logo"`, `width="2000" height="990"`, `alt="Beautiful Day Realty, LLC"`); a `main` with `<h1>Every beautiful day begins with home.</h1>` and one paragraph, the home hero copy from spec section 6; a weight specimen line showing DM Sans at 400, 500, 600 and 700. The layout links `css/site.css` through `@Assets[...]` and preloads `dm-sans.woff2`. Page title "Beautiful Day Realty | Houma & South Louisiana Real Estate". `<meta name="robots" content="noindex">` outside Production.
6. `tests/BeautifulDay.Tests` (xUnit, `Microsoft.AspNetCore.Mvc.Testing`, AngleSharp) with the tests named below. A helper finds the repository root by walking up to `BeautifulDayRealty.slnx`.

Acceptance:

- `dotnet build` (zero warnings) and `dotnet test` succeed from the repository root.
- The app starts; `GET /` is 200 and contains the tagline in the only `h1` and one `img` whose `src` ends `/images/BeautifulDayRealty_logo.webp` with the alt text above; `GET /healthz` is 200.
- Test: each of the four copied assets matches its handoff source (logo and JSON files byte for byte; for `site.css` see the next line).
- Test: the set of custom properties and values in the `:root` block of `site.css` equals that of `docs/beautiful-day-handoff/beautiful-day.css`.
- Test: `site.css` contains no `http:` or `https:`; the rendered home page references no stylesheet, font, image or script on another origin; no file under `Components/` contains `@rendermode` or `<script src` (the only script element ever allowed is the JSON-LD data block added in S10).
- Test: both font files exist, begin with the bytes `wOF2`, and together are at most 160 KB; both licence texts exist.
- Test: no project file references a package or project named `ListingSearch.*`.
- Test: `docs/contracts/SEARCH_URL_CONTRACT.md` exists and states "Contract version: 1".
- Manual, screenshots in the report at 1280 px and 375 px: headings render in Cormorant Garamond and body in DM Sans (not Georgia or Arial); the four specimen weights are visibly distinct; the browser's network panel shows requests only to `localhost`.
- The report records: where the font files came from, their sizes, the weight ranges found, and the output of `git status` (nothing committed unless the owner asked).

Out of scope: database, navigation, footer, any other page, any form.

---

## S1. Design system, site shell and settings

Scope:

- **Data:** `SiteDbContext`; entities `SiteSettings`, `SitePage`, `ContentBlock`, `Media` (table only; uploads arrive in S3); first migration; development migrate-and-seed at startup. Seed: `SiteSettings` per BD section 2 and 4 (legal name, display name, tagline, address, areas served, Equal Housing statement; phone, email, hours, licence blank; `SearchBaseUrl` from `Search:DefaultBaseUrl`); all fourteen `SitePage` rows with titles and descriptions from spec section 10. Cached settings/content reader (60 s, invalidated on save).
- **CSS** (`site.css`, tokens only): complete the handoff starter for the shell. Header layout and nav; `<details>` mobile menu below 64rem; footer; visible skip link; breadcrumbs; `.button` variants on dark surfaces (header and footer also carry `surface-dark`); `.eyebrow`; section rhythm; text-only and split hero; card; closing band; form-control styles as in the handoff; print basics. Motion: at most colour and opacity transitions, already disabled by the handoff's reduced-motion rule.
- **Components** (`Components/Layout`, `Components/Shared`): `MainLayout`, `SiteHeader`, `SiteNav`, `SiteFooter`, `NapBlock`, `SkipLink`, `Breadcrumbs`, `Hero` (split with image, or text-only when no image), `ClosingBand`, `ExternalLink`, `PageHead` (title, description, canonical from `Site:CanonicalOrigin`, robots), `LiveRoutes` service (BD 3.2; in this slice it knows only the `SitePage` rules), not-found page and error page per spec section 7.
- **Home page** in its S1 form: sections 1 (hero) and 9 (closing band) of spec section 6 from `ContentBlock` seeds (`home.1.*`, `home.9.*`). CTAs whose targets do not exist yet are not rendered, so until S2 the closing band has no button.
- **Favicon:** a plain black square (`favicon.ico` and a 180 px PNG) until Karly approves a key crop (BD Q7).
- **Tests:** `tests/BeautifulDay.A11y` (Playwright + `Deque.AxeCore.Playwright`; needs the Chromium download, ask first) with a sweep over a list of public routes, starting with `/` and a 404.

Acceptance:

- Home renders the legal name and address through `NapBlock` in the footer. With `Phone`, `Email`, `HoursText` or `LicenseText` blank there is no markup for that element; filling `Phone` with `PhoneVerified = false` still renders nothing; verified, it appears in the footer as a `tel:` link (integration tests).
- Changing a setting in the database changes the page after cache invalidation.
- The navigation on a fresh database shows no item whose route is not live (in S1: none of the nav targets exist, so only the logo and, later, buttons render; the test asserts no dead link exists on any page: every internal `href` returns 200).
- The header logo is the unchanged file with explicit dimensions on `#000000`; a screenshot at 1280 px and 375 px shows **no visible box edge** around it. If one is visible, stop and report; do not edit the file.
- Keyboard: skip link is the first stop, is visible when focused and moves focus to `main`; every control shows the focus ring; the mobile menu opens and closes with the keyboard and with scripting disabled.
- Exactly one `h1`, headings in order, landmarks `header`, `nav`, `main`, `footer`, on `/` and the 404 page.
- At 320 CSS px wide and at 200% text zoom there is no horizontal scroll and no clipped text (screenshots).
- Guard tests: no phone-shaped literal in public Razor files; "210 Edith" appears in no Razor file; `site.css` tokens still equal the handoff's; no colour literal outside the `:root` block except those already in the handoff file.
- Axe sweep on `/` and the 404 page: zero violations.
- CSS at most 35 KB compressed; no request leaves the origin.

---

## S2. Core public pages

Scope:

- **Seed copy:** `Data/Seed/content.json`, transcribed word for word from spec section 6 for `/`, `/buy`, `/sell`, `/relocate`, `/rentals`, `/contact`, `/home-valuation`, `/showing`, `/relocation-guide`, `/privacy`, `/accessibility` (keys per BD section 4). Two exceptions, both in `DESIGN_DECISIONS.md`: `privacy.body` is only the first sentence of the spec's privacy copy; the contact-panel body is not seeded as text because `NapBlock` renders the name and address.
- **Entity:** `Faq` (+ migration); seed the one `/sell` question, published.
- **Pages:** `/` (all nine sections; sections 4–8 render only under BD 3.2, so on a fresh database the page shows sections 1, 2, 3 and 9), `/buy`, `/sell`, `/relocate`, `/rentals`, `/privacy`, `/accessibility`, and `/contact`, `/home-valuation`, `/showing`, `/relocation-guide` as **intro plus contact panel only** (the forms arrive in S6; until then the form column shows nothing and the contact panel shows the address, plus phone when verified).
- **Components:** `ServiceCard`, `CardGrid`, `Steps` (ordered list), `ResourceLinks`, `FaqList` (`<details>`), `ContactPanel`, `SafeText` formatter and its use for body blocks.
- **CTAs** exactly as the spec lists them. A CTA to a route that is not live (guides, communities, team) and every "Search Homes" CTA (until S8) is not rendered; where the spec gives two CTAs the remaining one stands alone. Rentals CTAs go to `/contact?interest=rentals` (the parameter has no effect until S6).
- `LiveRoutes` and the navigation now include the four service pages; unpublishing one (database edit in this slice) removes it from the nav and returns 404.

Acceptance:

- Every route above returns 200 with its seeded title and meta description from spec section 10; headline and body text on each page equal the spec's (a test compares rendered text with `content.json`; the slice report confirms `content.json` was checked against the spec by eye).
- Home on a fresh database contains none of: "Meet Karly", an agent name, a community name card, a guide card, "In our clients' words" (integration test). With `Content:ShowDrafts` on in Development the draft sections appear with the "Draft, not public" marker; with the environment set to Production the flag has no effect (test).
- No page contains a digit-bearing claim (test: rendered text of these pages has no number other than the address, postal code and step numbering), no phone number and no email address on a fresh database.
- Every internal link on every page returns 200.
- A `<script>` typed into a content block renders as text (unit test of `SafeText`).
- One `h1`, ordered headings, breadcrumbs on all inner pages; axe sweep over every route in this slice: zero violations; 320 px and 200% checks repeated on `/`, `/sell` and `/contact`.

---

## S3. Admin sign-in, settings, content and media

Scope: Identity (role `Admin`), first-admin bootstrap from configuration, admin-host restriction for `/admin` and `/account`, sign-in/out, change password; static SSR editors for **Site settings**, **Pages**, **Content** blocks (grouped by page) and **FAQs**; dashboard with the launch-gate checklist (BD section 10); cache invalidation on save; `admin.css`. Media pipeline: upload validation (jpg, png, webp; magic bytes; 15 MB), EXIF stripped, WebP derivatives at 480/800/1200/1600/2000 px with **SkiaSharp** (added here), alt text or "decorative" required; `/media/{name}`; hero image selection on `SitePage`; `Hero` emits `srcset` with dimensions.

Acceptance:

- `/admin` on a non-admin host is 404; unauthenticated on the admin host redirects to sign-in; lockout after repeated failures; all admin POSTs carry antiforgery.
- Editing the phone, hours, a headline or a page title changes the public site without a restart. `SearchBaseUrl` refuses anything that is not an `https` origin without path.
- Upload rejects non-images and oversize files; an accepted photo yields derivatives no wider than the original; saving without alt text or the decorative tick is refused.
- With a hero image set, the page uses the split hero; with none, the text-only hero (no placeholder image).
- The checklist shows "not ready to launch" on a fresh database and lists each open gate.
- Admin pages work with scripting disabled and at phone width.

## S4. Team

Scope: `Agent` (+ migration); seeder reads the embedded `agents.json` per BD section 4; `/our-team` and `/our-team/{slug}` per the spec (the inquiry form section arrives in S6; until then the profile shows sections 1 and 2 and "Connect With {name}" links to `/contact?agent={slug}`); home sections 4 and 5; admin editor with photo, order, **approve** (with the confirmation screen) and **verify phone**; `AgentCard`; `LiveRoutes` and nav updated.

Acceptance:

- Fresh database: all three agents exist, none approved; `/our-team` and all three profile URLs are 404; "Our Team" is in no nav, footer or sitemap; no agent name appears on any public page (test).
- Approving Karly alone makes `/our-team`, her profile and home "Meet Karly" live; home agent cards stay hidden until a second agent is approved. Order is Karly, Angela, Sarah.
- A phone renders only when `PhoneVerified`; an agent email never renders; Sarah has no phone stored; an agent with no areas shows no service-areas section; an agent with no photo shows no image element.
- No statistic field, column or section exists (test: the `Agent` entity has only the properties in BD section 4).
- Unapproving an agent returns the profile to 404 and removes the card.

## S5. Communities

Scope: `Area` (+ migration); seed the four communities **unpublished** with the spec's copy (West End hero line per `DESIGN_DECISIONS.md`); `/communities`, `/communities/{slug}`; home section 6; shared blocks `community.2.*` and `community.3.*`; admin editor with the fair-housing reminder and image; `CommunityCard`.

Acceptance:

- Fresh database: `/communities` and the four slugs are 404 and unlinked; publishing one makes the index, that page and the home grid live.
- No search link appears on a community page in this slice.
- Seeded community copy contains no school ranking, safety or demographic wording (banned-phrase test over the seed).
- Slugs are the spec's and do not change when the name is edited.

## S6. Lead capture

Scope: `LeadGuard`, email senders and outbox in `Common/`; `Lead`, `OutboxEmail` (+ migration); outbox background service and `/internal/run/outbox`; shared `LeadForm` parts and `ErrorSummary`; the five forms in BD section 5 (not newsletter) on `/contact`, `/home-valuation`, `/showing`, `/relocation-guide` and agent profiles; `?interest=` and `?agent=` preselection; `/thanks/{kind}` with the spec's success copy; acknowledgement emails (off by default); rate limiter; admin leads inbox, CSV export and dashboard counts.

Acceptance:

- A valid post of each kind saves one lead with its fields, source path, referrer host and `utm_*` values, queues one notification (plus the agent's when routed to an agent with an email), and redirects to its thanks page; refreshing does not duplicate.
- Required rules match BD section 5, including phone required when Call or Text is chosen and email required on the relocation form.
- Invalid posts re-render with a linked error summary, inline messages, `aria-invalid` and all values preserved. Every input has a programmatic label and correct `autocomplete`.
- An unknown or unapproved `agent` value is ignored on GET and rejected on POST.
- Honeypot or too-fast posts get the thanks page, are stored as `Spam`, send nothing. The sixth post from one IP in 10 minutes gets 429.
- With the mail sender failing, the lead is saved and the outbox row retries without creating a second lead. With the database save failing, the page shows a recoverable error and no thanks page.
- With `SendAcknowledgements` off (default) no visitor email is queued. An acknowledgement never contains the visitor's message.
- No lead field appears in any redirect URL. Blank `LeadNotifyEmails` shows the admin warning.

## S7. Guides

Scope: `Guide`, `GuideSource` (+ migration); seed the six guides unpublished (spec sections 6 and 9); `/guides`, `/guides/{slug}` (70ch article column, author and reviewed date, sources panel, related guides, CTA); home section 7 and the "Read Our Guides" CTAs; admin editor; `GuideCard`; print stylesheet for guide pages.

Acceptance:

- Fresh database: `/guides` and all six slugs are 404 and unlinked; no "Read Our Guides" CTA exists anywhere.
- A guide cannot be published without a reviewed date and a URL on every source; once published it shows author, "Reviewed {month year}" and its sources, each external link naming its destination.
- The newsletter section of `/guides` is absent (S11).
- Seeded bodies contain no premium figures, percentages or "does not flood" statements (review noted in the report).

## S8. Search links

Scope: `SearchContract/SearchLinkBuilder` and `SearchQueryWriter` written from the contract (version 1); **Search Homes** in the header, home hero, `/buy` hero and 404 page; **Search {Community} Homes** on community pages; admin: `SearchBaseUrl`, `SearchAccountKey`, `SearchSendReturnUrl` with a "Test link" anchor, and `Area.SearchQuery` (paste a query or URL, stored canonical). No search form, no redirect endpoint, no chips.

Acceptance:

- Every vector in the contract's section 7 passes against the builder (data-driven test); a non-https return URL is refused (vector 17).
- With `SearchBaseUrl` blank, no search CTA exists in any page's HTML.
- With it set, header and hero link to `{base}/` with `returnUrl` equal to the canonical URL of the current page; a community with a blank `SearchQuery` links to the search home, one with `city=Houma` links to `{base}/search?city=Houma&returnUrl=...`.
- An invalid pasted query is refused with a reason; a stored query is canonical.
- No public page contains a `<form>` whose action is a search URL or an `<input type="search">` (test).
- A fresh database created with the Production configuration has `SearchBaseUrl = https://search.beautifuldayrealty.com`; with the Development configuration it is blank (test of the seeder).
- End to end (needs the search service): brokerage page → search → **Back to** link returns. If the service is not available this one check is recorded as deferred and becomes part of launch gate G8.

## S9. Site notice (small)

Scope: `SiteNotice` (+ migration), admin screen usable at phone width, `NoticeBar` above the header (plain text, optional link, tokens only); `Storm` tone adds a hurricane-guide callout at the top of home when that guide is published.

Acceptance:

- An active notice renders on every page as ordinary text (not `role="alert"`); an expired or blank one renders nothing, with no admin action needed at expiry.
- Storm tone with the hurricane guide unpublished shows the bar and no callout.
- Axe and contrast checks pass with the bar present.

## S10. SEO, hardening, performance, publish package

Scope: canonical, Open Graph, `noindex` outside Production; `JsonLdBuilder` (brokerage node, `Person`, `BreadcrumbList`, `Article`); `sitemap.xml`, `robots.txt`; apex-to-`www` redirect; security headers and CSP; forwarded headers; cache headers for static assets and fonts; `web.config`; `scripts/publish.ps1`; idempotent migration script; `docs/DEPLOY.md` with the launch checklist (gates G1–G8, DNS records, Google Business Profile parity, the search side's return-host allowlist entry `beautifuldayrealty.com`). **This slice does not deploy.**

Acceptance:

- With seed settings and origin `https://www.beautifuldayrealty.com`, the brokerage JSON-LD equals `Fixtures/brokerage.schema.template.json` after substitution (semantic JSON comparison); `telephone` appears only when the phone is verified; the node has one stable `@id`; no rating markup exists.
- The sitemap contains exactly the live routes; a request to the apex host returns 301 to the same path on `www`.
- Headers on every response; the site runs under its own CSP with no console violations.
- Axe sweep over every public route with all content published in a test database: zero violations. Manual pass recorded: keyboard only, 200% text, 400% zoom, 320 px, a screen reader, reduced motion.
- Lighthouse mobile on home, a community, a guide and `/home-valuation`: Performance at least 95, Accessibility 100, LCP at most 2.0 s, CLS at most 0.05; budgets in `ARCHITECTURE.md` section 7 met (figures in the report).
- The publish script produces a folder that runs under IIS in-process hosting on the development machine. Nothing is uploaded anywhere.

## S11. Newsletter (optional; only when Karly commits to a cadence)

Scope: subscriber table, the `/guides` form, double opt-in confirmation email with a signed link, signed unsubscribe link, export of confirmed addresses, privacy-page wording; `NewsletterEnabled` switch.

Acceptance:

- With the switch off there is no newsletter form anywhere and a direct post is rejected.
- An address is exportable only after confirmation; unsubscribe works without sign-in and is immediate; consent time and privacy version are stored.
