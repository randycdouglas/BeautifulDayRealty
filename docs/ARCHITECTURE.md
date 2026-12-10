# BeautifulDayRealty architecture (brokerage website)

Revised 2026-12-08 after the approved creative handoff. `DESIGN_DECISIONS.md` lists what changed and why.

This repository, `github.com/randycdouglas/BeautifulDayRealty`, holds **one** application: `BeautifulDay.Web`, the marketing website for Beautiful Day Realty, LLC (Houma, Louisiana), served at **`https://www.beautifuldayrealty.com`**. Single tenant, single database.

Listing search is **not** in this repository. It is a separate hosted service (`github.com/randycdouglas/RealEstateMLS`) that this site links out to. The two share no code, no database and no build. This site knows the search service only as a configured base URL plus the public URL contract, a copy of which is kept at `docs/contracts/SEARCH_URL_CONTRACT.md`. This site has **no property-search UI of its own**.

## Documents and authority

| Document | Owns |
| --- | --- |
| `beautiful-day-handoff/DESIGN_SPEC.md` (+ `beautiful-day.css`, `agents.json`, `brokerage.schema.template.json`, logo) | **Creative source of truth** ("Timeless Elegance"): brand, voice, tagline, tokens, fonts, sitemap and URLs, page sections and copy, component behaviour, form fields and success copy, SEO titles and descriptions, imagery, agents. Read-only; never edited |
| `ARCHITECTURE.md` (this file) | Stack, repository layout, conventions, hosting, testing |
| `BROKERAGE_SITE_DESIGN.md` (BD) | Routes, visibility rules, data model, lead pipeline, search links, admin, SEO mechanics, launch gates |
| `BUILD_SLICES.md` | Build order and acceptance criteria |
| `DESIGN_DECISIONS.md` | Every conflict between the handoff and the architect docs, and its resolution |
| `contracts/SEARCH_URL_CONTRACT.md` | Verbatim copy of the search service's link contract (canonical file is in the RealEstateMLS repo) |
| `BRAND_AND_UX_DESIGN.md` (BX) | **Superseded.** Only the parts listed in its banner remain in force |
| `CHATGPT_DESIGN_REVIEW_PROMPT.md` | Historical: the prompt that produced the handoff |

Where the handoff and these docs disagree on creative direction, copy, URLs, tokens or agents, the handoff wins. Where the handoff is silent, these docs decide.

Working agreement: design comes from Fable (these docs), implementation from Sonnet, one slice at a time from `BUILD_SLICES.md`. A slice that needs a decision not written here or in the handoff stops and asks; it does not invent one.

## Fixed requirements (from the owner)

1. .NET 10, Blazor, **static server-side rendering**.
2. Plain CSS using the handoff's design tokens. No CSS framework.
3. The black-and-silver logo is preserved exactly.
4. The "Timeless Elegance" direction is followed.
5. Agents Karly Rodrigue, Angela Fanguy and Sarah Smith are included, each hidden until confirmed.
6. No sales statistics, anywhere, ever.
7. No fabricated testimonials, contact details or credentials.
8. No property-search UI; link out to the search service by its contract.
9. WCAG 2.2 AA.
10. No unnecessary dependencies.
11. No deployment without the owner's approval.

## 1. Repository layout

```text
C:\Users\rdouglas\source\repos\
  BeautifulDayRealty\              this repo (git initialised, remote origin set, no commits yet)
    .gitignore  .gitattributes  global.json
    BeautifulDayRealty.slnx
    Directory.Build.props          net10.0, Nullable, ImplicitUsings, TreatWarningsAsErrors
    assets\brand\                  bdr-logo-original.jpg (archive only; not served)
    docs\
      beautiful-day-handoff\       read-only creative handoff
      contracts\SEARCH_URL_CONTRACT.md
    scripts\                       make-schema.ps1, release-check.ps1 (checks and packages, never uploads), publish-prod.ps1 (the only script that deploys), save-deploy-password.ps1
    src\
      BeautifulDay.Web\
        Components\                App.razor, Routes.razor, Layout\, Pages\, Shared\ (public), Admin\
        Common\                    Slug, LeadGuard, SafeText, Email\
        Data\                      SiteDbContext, entities, Migrations\, Seed\ (seeder + agents.json, content.json)
        SearchContract\            SearchLinkBuilder, SearchQueryWriter
        Seo\                       JsonLdBuilder, PageMeta
        wwwroot\
          css\site.css             starts as a copy of the handoff CSS
          fonts\                   three WOFF2 files + their OFL licence texts
          images\BeautifulDayRealty_logo.webp   byte-identical copy of the handoff logo
    tests\
      BeautifulDay.Tests\          unit + integration (Fixtures\brokerage.schema.template.json)
      BeautifulDay.A11y\           axe sweep through Playwright (added in S1)
  RealEstateMLS\                   sibling folder, the other repo (listing search service)
```

One web project. No class library: the helpers are small and live in folders of the web project.

### 1.1 Where the handoff assets go

| Handoff file | Project location | Rule |
| --- | --- | --- |
| `BeautifulDayRealty_logo.webp` | `src/BeautifulDay.Web/wwwroot/images/BeautifulDayRealty_logo.webp` | Byte-identical (test compares the two files). This is the path the JSON-LD template expects. Never resized, recoloured, re-encoded or cropped; the browser scales it. Shown only on `#000000` bands |
| `beautiful-day.css` | `src/BeautifulDay.Web/wwwroot/css/site.css` | Copied in S0, then grown by later slices. The `:root` custom properties stay value-identical to the handoff (test). One stylesheet for the public site; no CSS isolation files, no inline styles |
| `agents.json` | `src/BeautifulDay.Web/Data/Seed/agents.json` (embedded resource) | Identical copy (test). Read once by the seeder into `Agent` rows; after that the database is the truth |
| `brokerage.schema.template.json` | `tests/BeautifulDay.Tests/Fixtures/brokerage.schema.template.json` | Golden fixture: the JSON-LD the builder emits from seed settings must equal it once `{{canonicalOrigin}}` is substituted |
| `DESIGN_SPEC.md` | stays in `docs/beautiful-day-handoff/` | Section 6 copy and section 10 titles are transcribed into `Data/Seed/content.json` in S2 |

### 1.2 Fonts

The handoff names the faces and ships no files. Both are free under the SIL Open Font License 1.1 and are self-hosted; the running site makes no request to any font service.

| Family | Use | File | Declared weight range |
| --- | --- | --- | --- |
| **Cormorant Garamond** (variable, `wght`) | Headings, 500–600 | `wwwroot/fonts/cormorant-garamond.woff2` | as verified, expected `300 700` |
| **DM Sans** (variable, `wght`; `opsz` left at its default) | Body, navigation, controls: 400, 500, 600, 700 | `wwwroot/fonts/dm-sans.woff2` | as verified, expected `100 1000` |

- Upright, Latin subset only. No italic files in v1; headings are never italic.
- Source (one-time download during S0, by the implementer, with the owner's OK): the Latin-subset variable WOFF2 that Google Fonts serves for each family, or the variable TTFs in the `google/fonts` GitHub repository (`ofl/cormorantgaramond`, `ofl/dmsans`) subset and converted with a throwaway tool that is not part of the solution. Each family's `OFL.txt` is saved beside the files as `OFL-CormorantGaramond.txt` and `OFL-DMSans.txt`.
- The `@font-face` `font-weight` ranges in `site.css` are set to what the files actually contain. `font-synthesis-weight: none` is set on `html` so a missing weight shows up as visibly wrong instead of as faux bold.
- **Fallback if a variable file cannot be obtained:** static WOFF2 files, Cormorant Garamond 500 and 600, DM Sans 400, 500, 600 and 700, with one `@font-face` rule per file. Record which path was taken in the S0 report.
- Budget: fonts total at most 160 KB; only `dm-sans.woff2` is preloaded. **Amended by slice V1:** a third file, `cormorant-garamond-italic.woff2` (variable italic, 300–700, Latin), is added for italic heading lines; the 160 KB budget now covers three files, the italic is preloaded on the home page only, and `font-synthesis: none` replaces `font-synthesis-weight: none`. The italic file is the Latin block Google Fonts serves for Cormorant Garamond italic (`ital,wght@1,300..700`, file `co3ZmX5slCNuHLi8bLeY9MK7whWMhyjYrEtImSo.woff2`, 39,260 bytes, variable `wght` 300 to 700), downloaded 2026-12-08; the existing OFL text covers it.
- `font-display: swap`; fallbacks are the handoff's (`Georgia, serif` and `Arial, sans-serif`).

### 1.3 Small helpers: owned code, no shared package

| Piece | Here | Relationship to the search repo |
| --- | --- | --- |
| `Slug` | `Common/` | Independent |
| `LeadGuard` | `Common/` | Independent. Honeypot + minimum fill time + field limits |
| `SafeText` | `Common/` | Allowlist formatter for admin-typed body text (paragraphs, headings, links, bold, lists). No raw HTML from admin reaches a page |
| `IEmailSender`, `SmtpEmailSender` (MailKit), `LogEmailSender`, outbox | `Common/Email/` | Independent |
| `SearchLinkBuilder`, `SearchQueryWriter` | `SearchContract/` | **Bound by the contract.** Builds search-service URLs from the base URL, optional account key, query fields and an optional return URL; canonicalizes a query pasted into admin. Its tests implement every vector in the contract's section 7 |

Rules:

- **No NuGet package, submodule or project reference to the RealEstateMLS repo.** The only cross-repo obligation is the URL contract.
- `SearchContract/` carries a constant with the contract version it implements (`"1"`).
- Removed from the earlier design: `BrandColor`, `BrandPalette`, the SVG sanitiser, logo upload slots (see `DESIGN_DECISIONS.md` rows 5 and 20).

## 2. Stack and rendering model

- .NET 10 (SDK 10.0.401 is installed), Blazor Web App created with `--interactivity None --empty`, EF Core 10, SQL Server (LocalDB `MSSQLLocalDB` in development), ASP.NET Core Identity, MailKit, SkiaSharp (photo derivatives, from S3).
- **Every page is a static server-side rendered Razor component, admin included.** No `@rendermode`, no `AddInteractiveServerComponents`, no SignalR, and the `blazor.web.js` script tag is removed from `App.razor`.
- **No JavaScript is shipped in v1.** The mobile menu and FAQ are native `<details>`. Forms are `<form method="post">` with `@formname`, `<AntiforgeryToken />` and `[SupplyParameterFromForm]`, validated on the server. Admin editing is ordinary forms and multipart uploads. Adding a script needs an architect decision.
- No CDN, no npm, no build step beyond `dotnet`.

## 3. Conventions

- **Data access:** `IDbContextFactory<SiteDbContext>`; a short-lived context per operation; `AsNoTracking` for reads. Development migrates and seeds at startup. Production gets its **schema** from idempotent SQL scripts (`dotnet ef migrations script --idempotent`), never `Migrate()` at startup; a database that is behind stops the start. **Seed content** is inserted by the seeder at startup in every environment, insert-missing-only: a keyed row is added only when its key is absent, a list set (FAQs, later agents, communities, guides) is applied once and recorded in `SeedSet`. The seeder never updates or deletes, so admin edits and deletions survive every redeploy (slice D1).
- **Facts about the firm are data, not code.** Phone, hours, licence wording and agent details are stored rows edited in admin. A blank value hides its element. No placeholder is ever rendered. Tests grep public Razor files for phone-number-shaped literals.
- **Nothing unverified is public.** Agents render only when approved; an agent's phone only when marked verified; communities and guides only when published; testimonials only when published. There is no statistics entity.
- **Copy is seed data.** The handoff's copy is seeded into the database and stays editable. Razor files hold structure and CTA labels, not paragraphs.
- **Development preview of drafts:** `Content:ShowDrafts` (read only when the environment is Development) renders unpublished and unapproved content with a visible "Draft, not public" marker so the owner can review pages before admin exists. In any other environment the key is ignored (test).
- **Admin host:** `/admin` and `/account` answer only on hosts listed in `Admin:Hosts`; other hosts return 404 for those paths. A host that is in `Admin:Hosts` and is not the canonical host is admin-only: it serves no public page (plain 404), only admin routes, health, robots and static assets.
- **Identity:** cookie auth, lockout on, no public registration. The first admin is created at startup from `Admin:Email` / `Admin:Password` (user-secrets in development, host environment in production) when no admin exists. Secrets never live in the repo.
- **Uploads:** photographs only (jpg, png, webp; magic-byte check; 15 MB cap), EXIF stripped, WebP derivatives generated at upload with SkiaSharp. Stored under `App_Data/media` with random file names so a publish never wipes them; served by `/media/{name}` with long cache headers. The logo is not an upload.
- **Public form protection:** antiforgery, `LeadGuard`, and the ASP.NET rate limiter partitioned by client IP (`CF-Connecting-IP` when the connection comes from a trusted proxy network, else the connection address; `Common/ClientAddress`). No CAPTCHA.
- **Email:** a lead is saved first, then mailed through an outbox table drained by a background service. A mail failure never loses a lead. Development uses `LogEmailSender`; production mail stays off until configured and approved.
- **Security headers:** HSTS, `X-Content-Type-Options`, `Referrer-Policy: strict-origin-when-cross-origin`, `frame-ancestors 'none'`, and a CSP of `default-src 'self'` with no script sources at all (widened for Cloudflare Web Analytics only if that setting is turned on).
- **Canonical host:** `Site:CanonicalOrigin` is the single source for canonical tags, the sitemap, JSON-LD and the `returnUrl` sent to the search service. In production a request for a host in `Site:RedirectHosts` (the apex) gets a 301 from the application to the same path and query on `www`. The application is the authority for this redirect; a Cloudflare rule is optional and must match it exactly. The hosting panel's own domain redirect stays off (it would also catch `admin.`).
- **Indexing is closed until launch:** a response is indexable only in Production, with `Site:LaunchApproved` true, on the canonical host. Otherwise it carries `X-Robots-Tag: noindex, nofollow`, pages carry a robots meta, and `robots.txt` disallows everything.
- **Hosting:** one monsterasp.net site (IIS, in-process hosting), one SQL Server database, Cloudflare in front (proxied, Full (strict)). `X-Forwarded-Proto` is trusted for scheme only, and only from the networks in `ForwardedHeaders:KnownNetworks` / `KnownProxies` (Cloudflare's published ranges); `X-Forwarded-For` and `X-Forwarded-Host` are never read. Outside Development the app runs startup checks (configuration, writable key and media folders, database reachable and up to date) and refuses to start with one clear message. Data-protection keys are persisted to `DataProtection:KeyPath`. `/healthz` includes a database check; `/internal/diag` (token-protected) reports what the host actually sends.
- **Background work on IIS:** the app pool can idle. The outbox drains in a `BackgroundService` and also behind a token-protected `POST /internal/run/{job}` endpoint so an external scheduler can wake the app.
- **Time:** UTC in the database; displayed in `America/Chicago` through an injected `TimeProvider`.
- **Git:** the implementer commits when the owner asks; nothing is pushed or deployed without approval.

## 4. Configuration keys

`ConnectionStrings:Default`, `Site:CanonicalOrigin`, `Site:RedirectHosts`, `Site:LaunchApproved`, `ForwardedHeaders:KnownNetworks`, `ForwardedHeaders:KnownProxies`, `Security:HttpsRedirect`, `Security:Hsts`, `Security:HstsDays` (1 to 730, default 30; launch sets 365), `Security:LoginRateLimit:Permits` and `:WindowMinutes` (default 10 per 5 minutes per client address), `DataProtection:KeyPath`, `Media:Path`, `Admin:Hosts`, `Admin:Email`, `Admin:Password`, `Email:*` (Host, Port, User, Password, From), `LeadCapture:*` (RateLimit:Permits, RateLimit:WindowMinutes, Worker:Enabled), `Internal:JobToken`, `Search:DefaultBaseUrl`, `Search:ApiBaseUrl`, `Search:SettingsToken`, `Search:AreaSource` (L10-A listing area page; server `appsettings.Local.json` only), `Content:ShowDrafts` (Development only). Everything else is an admin setting in the database.

`Search:DefaultBaseUrl` only supplies the initial value of the admin setting `SiteSettings.SearchBaseUrl` when the settings row is first created. `appsettings.Production.json` and `appsettings.Development.json` both leave it blank (S8: the search site is not live yet, so a fresh database ships no search link). After that the admin setting is the truth: the owner enters the address when the search site answers, and can clear it to hide every search link.

## 5. Environments and domains

| | Development | Production |
| --- | --- | --- |
| This site (`Site:CanonicalOrigin`) | `https://localhost:7101` | `https://www.beautifuldayrealty.com` |
| Redirected to the site | | `beautifuldayrealty.com` (301, path kept) |
| Admin | `https://localhost:7101/admin` | `https://admin.beautifuldayrealty.com/admin` |
| Search service it links to (other repo) | blank by default; `https://localhost:7102` with account key `beautifulday` when testing against a local search service | blank until the owner sets it in admin (the future tenant host is `https://search.beautifuldayrealty.com`; there is no separate platform domain yet, so no account key) |

On the search side, the tenant's return-host allowlist lists `beautifuldayrealty.com` (which also allows `www`). That is a deployment step in the other repository.

The site builds, tests and runs without the search service. With `SearchBaseUrl` blank every search call-to-action is absent and the home page's first button goes to `/buy`. Links are built by `SearchContract/SearchLinkBuilder` (contract version 1, `docs/contracts/SEARCH_URL_CONTRACT.md`); the server never probes the address. Launch gate G8 (BD section 10) requires a set address to answer before launch, or the setting to be left blank.

## 6. Testing

- **Unit:** `LeadGuard`, `Slug`, `SafeText`, `SearchLinkBuilder` / `SearchQueryWriter` against the contract vectors, `JsonLdBuilder` against the template fixture.
- **Guard tests:** handoff asset copies identical to their sources; `site.css` tokens equal to the handoff tokens; no `http(s)` URL in `site.css` and no stylesheet, font, image or script loaded from another origin; no project or package reference to anything named `ListingSearch.*`; no phone-shaped literal and no street address in public Razor files (address only in `NapBlock`); no `@rendermode` and no `<script src` anywhere under `Components/`.
- **Integration** (`WebApplicationFactory`, a throwaway LocalDB database per test class, HTML parsed with AngleSharp): page rendering, hide-when-blank and live-route rules, one `h1` and ordered headings on every public route, lead capture, admin authorisation, sitemap and JSON-LD content.
- **Accessibility** (`tests/BeautifulDay.A11y`, Playwright + axe): zero violations on every public route. Kept in its own project because it needs a browser download; the main test project has no such need.
- **Manual pass per release** (handoff section 10): keyboard only, 200% text zoom, 400% browser zoom, 320 CSS px reflow, a screen reader, reduced motion.

## 7. Performance budgets

Lighthouse mobile: Performance at least 95, Accessibility 100; LCP at most 2.0 s, CLS at most 0.05. CSS at most 35 KB compressed in one file; JavaScript 0; fonts at most 160 KB in three files (two before slice V1); hero image at most 140 KB at mobile width; no third-party requests (one if Cloudflare Web Analytics is enabled).

## 8. Non-goals (v1)

Listing data, IDX display, any MLS feed, any property-search form or results on this site; iframe or script embeds of the search; sales statistics of any kind; a review-import or rating display; a CMS page builder; a blog engine; a newsletter sending system; automated valuation; online payments or booking; rental calendars; multi-language; client-side interactivity.

In scope and not to be confused with the above: the **home valuation request** is a lead form answered by a person; **guides** are structured rows edited in admin, not a blog.

### Listing area (L10-A)

The admin page `/admin/search-area` reads and sets the parish filter of the separate search service through `Common/SearchAreaClient.cs` (two token-protected endpoints, header `X-Internal-Token`). BDR stores nothing. `Search:ApiBaseUrl` (an https origin, deliberately not the owner-editable `SiteSettings.SearchBaseUrl`), `Search:SettingsToken` (32 characters or more) and `Search:AreaSource` (default `roam`) live only in the server's `appsettings.Local.json`; without them the page says it is not connected and shows no form. Public pages never call the search service (S8 decision S-3 still holds; a guard enforces it). Design: `docs/S14_LISTING_AREA_DESIGN.md`.

The Appearance page also tells the search service which look the site uses (S17): `Common/SearchAppearanceClient.cs` posts `{ "theme": key }` to `/internal/tenants/{tenant}/appearance` on save, `Themes/SearchAppearanceWorker.cs` retries until acknowledged, and the acknowledgement is the admin-only content block `site.theme.search`. Design: `docs/S17_SEARCH_APPEARANCE_SYNC.md`.
