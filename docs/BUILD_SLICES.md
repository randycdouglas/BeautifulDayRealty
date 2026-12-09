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

`S0` scaffold and handoff assets → `S1` design system, shell and settings → `S2` core public pages → **`D1` deploy readiness** → `S3` admin → **`V1` visual fidelity** → `S4` team → **`V3` restyle** → `S6` lead capture → `S5` communities → `S7` guides → `S8` search links → `S9` site notice → `S10` SEO, hardening and publish package. **`S11` (newsletter) is deferred by the owner (2026-12-08) and is not scheduled.**

**Remaining slices (2026-12-08):** S6, S5, S7, S8, S9, S10 are built in that order, each from its own design document (`S6_LEAD_CAPTURE_DESIGN.md`, `S5_COMMUNITIES_DESIGN.md`, `S7_GUIDES_DESIGN.md`, `S8_SEARCH_LINKS_DESIGN.md`, `S9_SITE_NOTICE_DESIGN.md`, `S10_SEO_HARDENING_DESIGN.md`). Where a design document and the entry below disagree, the design document wins. `REMAINING_SLICES_RELEASE_PLAN.md` covers the schema import (one migration in total, `AddLeads`, which does not stop the site from starting) and the single release at the end. New UI text, comments and identifiers use American English.

Deployment is not a slice. The owner decided (2026-12-08) to put the site on the production host early, **unlaunched**: reachable, but closed to search engines until `Site:LaunchApproved` is set (D1). D1 makes the application safe to deploy at any point from then on; it does not deploy. Each deploy is a runbook operation (`DEPLOYMENT_RUNBOOK.md`) done on the owner's instruction. Going live (launch gates, BD section 10) is a separate, later decision.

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

## D1. Deploy readiness

Purpose: make the S2 application safe to run on the production host (monsterasp IIS in-process, behind Cloudflare proxied, SSL mode Full (strict), database reachable only from the host) **before launch approval**, and keep it safe across every later redeploy. This slice does not deploy and adds no package. Hosting facts are in `DEPLOYMENT_RUNBOOK.md` (appendix has the real identifiers). If a fact there contradicts what you observe, stop and ask.

Decisions this slice implements (reasons in `DESIGN_DECISIONS.md`, "Early deploy"):

| # | Topic | Decision |
| --- | --- | --- |
| 1 | Production content | The seeder runs at startup in **every** environment, insert-missing-only. Only Development calls `Migrate()`; elsewhere the schema still comes from the imported script and a database that is behind stops the start |
| 2 | Apex host | The app 301s hosts in `Site:RedirectHosts` to `Site:CanonicalOrigin`, path and query kept. `admin.*`, `www` and `*.siteasp.net` are never redirected. The monsterasp panel's "redirect all domains to one" stays **off** |
| 3 | Proxy trust | One configured list of trusted proxy networks (Cloudflare's published ranges). From those addresses only: `X-Forwarded-Proto` sets the scheme, `CF-Connecting-IP` gives the client address. `X-Forwarded-For` and `X-Forwarded-Host` are never read |
| 4 | Startup checks | Outside Development the app validates configuration, folders and database before serving and refuses to start with one message listing every failure. Data-protection keys are persisted to a folder **now** |
| 5 | Admin host before S3 | A host that is admin-only answers 404 (plain, unbranded) for everything except health, robots and static assets |
| 6 | Indexing | Closed by default: `noindex` header and meta on every response and `robots.txt` `Disallow: /`, until `Site:LaunchApproved` is `true` **and** the environment is Production **and** the request host is the canonical host |

### D1.0 Repository hygiene (do first)

- `src/BeautifulDay.Web/appsettings.json` in the working tree currently holds the **production connection string with its password** (uncommitted). Restore `ConnectionStrings:Default` to the LocalDB value from the last commit. The production string lives only in the server's `appsettings.Local.json`. Do not copy the password anywhere, including the slice report.
- Two publish profiles exist. Keep the committed `BeautifulDayRealty-WebDeploy.pubxml` (already filled for `site115684`, saves no password, `ExcludeApp_Data` true). The untracked `site115684-WebDeploy.pubxml` and its `.user` file were generated by Visual Studio; ask the owner before deleting them, and do not commit them.
- The publish output must never contain an `App_Data` folder or `appsettings.Local.json` (project file rule plus test below).

### D1.1 Seeding in every environment

- New entity `SeedSet` (`Name` string, max 64, unique; `AppliedUtc`) + migration `AddSeedSet`.
- `Seeder` keeps its rule "insert missing rows only; never update, never delete", made precise:
  - **Keyed rows** (the `SiteSettings` singleton, `SitePage` by `Key`, `ContentBlock` by `Key`): on every start, insert a row only when its key is absent. A row that exists is never touched, whatever it contains (edited, blanked or unpublished).
  - **List sets** (rows an editor may delete; today `Faq`, later agents, communities, guides): each set has a name (`faq-1`). When no `SeedSet` row has that name: insert the set's rows only if the target table is empty, then record the `SeedSet` row, in the same save. When the `SeedSet` row exists: do nothing, ever. This replaces the current "seed FAQs when the table is empty" rule, which would bring back questions after an editor deleted them all.
  - One transaction per run. A unique-key failure caused by a second instance starting at the same moment is logged as a warning and ignored.
- Startup:
  - Development: `Migrate()` then seed (unchanged).
  - Any other environment: never `Migrate()`. After the startup checks (D1.4) confirm the database answers and has no pending migration, run the same seed.
- `Search:DefaultBaseUrl` keeps its meaning (initial value only, when the settings row is created).
- Later slices add their seed rows under these two rules and nothing else; a production redeploy then delivers new seed content without any SQL data script.

### D1.2 Hosts: canonical redirect and admin-only host

New keys: `Site:RedirectHosts` (string array; Production `["beautifuldayrealty.com"]`, otherwise empty).

- **Canonical redirect.** A request whose host (case-insensitive, port ignored) is in `Site:RedirectHosts` gets a redirect to `Site:CanonicalOrigin` + path base + path + query string, unchanged and still encoded. Status 301 for GET and HEAD, 308 for any other method. It runs before HTTPS redirection, so `http://beautifuldayrealty.com/buy?x=1` reaches `https://www.beautifuldayrealty.com/buy?x=1` in one hop. No other host is redirected by host name: `www`, `admin.beautifuldayrealty.com`, `site115684.siteasp.net` and `localhost` are served as they are.
- **Admin-only host.** A host is admin-only when it is listed in `Admin:Hosts` and is not the host of `Site:CanonicalOrigin` (so Development, where one host does both, is unaffected). On an admin-only host a request is passed on only when its path is `/healthz`, `/robots.txt`, `/favicon.ico`, `/apple-touch-icon.png`, or starts with `/admin`, `/account`, `/css/`, `/fonts/` or `/images/`. Every other path, `/` included, gets status 404 with the plain-text body `Not found` and no branded page (the branded page's links would all be dead on that host). `/admin` and `/account` do not exist yet, so they fall through to the ordinary 404. S3 adds its routes, `/media/`, and a redirect from `/` to `/admin` on this host.
- `*.siteasp.net` (the host's own test address) serves the public site directly, bypassing Cloudflare, so a deploy can be checked independently of DNS. It is never indexable (D1.5) and its pages' canonical links point at `www`.

### D1.3 Proxy trust, HTTPS and HSTS

New keys: `ForwardedHeaders:KnownNetworks` (CIDR strings), `ForwardedHeaders:KnownProxies` (single addresses), `Security:HttpsRedirect` (bool, default `true`), `Security:Hsts` (bool, default `true`).

- `appsettings.Production.json` ships `ForwardedHeaders:KnownNetworks` with Cloudflare's published IPv4 and IPv6 ranges, copied from `https://www.cloudflare.com/ips-v4` and `https://www.cloudflare.com/ips-v6` (this one-time read is allowed; record the date in the report and in the runbook appendix). `KnownProxies` ships empty. Both are empty outside Production.
- `Common/TrustedProxies`: built from the two keys; answers "is this remote address trusted" (IPv4-mapped IPv6 addresses compared as IPv4). A malformed entry fails the startup checks. Nothing is trusted by default: the framework's loopback defaults are cleared.
- `UseForwardedHeaders` is the first middleware, with `ForwardedHeaders.XForwardedProto` only, `ForwardLimit = 1`, and the trusted lists above. In .NET 10 use `KnownIPNetworks`; `KnownNetworks` is obsolete and fails the zero-warnings rule.
- `Common/ClientAddress`: returns the address in `CF-Connecting-IP` when the connection's remote address is trusted and the header holds exactly one valid IP address; otherwise the connection's remote address. Used by the diagnostic endpoint now and by the S6 rate limiter later. It never reads `X-Forwarded-For`.
- HTTPS redirection outside Development: `HttpsPort = 443`, status 308, on unless `Security:HttpsRedirect` is `false`. HSTS outside Development: `max-age` 30 days, no `includeSubDomains` (the `search` subdomain is another service), no preload, on unless `Security:Hsts` is `false`. S10 may lengthen it. The two switches exist so a redirect loop on the host can be stopped from the server's `appsettings.Local.json` without a redeploy.
- Why no loop: under Full (strict) Cloudflare reaches IIS over HTTPS, so the scheme is already `https`; a trusted `X-Forwarded-Proto: http` (visitor came by plain HTTP) produces one redirect to HTTPS, after which the header says `https`. Under a mistaken Flexible mode the trusted header also prevents the classic loop.
- Middleware order: forwarded headers → canonical redirect → HTTPS redirection → HSTS → indexing header (D1.5) → admin-only host gate → exception handler and status-code pages → antiforgery → endpoints.

### D1.4 Startup checks, data protection, health, diagnostics

- **Data protection:** when `DataProtection:KeyPath` is set (any environment), `PersistKeysToFileSystem` to that folder and `SetApplicationName("BeautifulDay.Web")`. No key encryption at rest (DPAPI is not dependable for an app pool on shared hosting; the folder is never web-served). Development leaves the key unset.
- **Paths:** `DataProtection:KeyPath` and `Media:Path` may be absolute or relative to the content root. `appsettings.Production.json` replaces the two `REPLACE_...` placeholders with `App_Data/keys` and `App_Data/media` (the Storefront project runs this way on the same host; Web Deploy keeps them because the profile sets `SkipExtraFilesOnServer` and the publish output has no `App_Data`). The server's `appsettings.Local.json` may point them outside the site folder instead. `Media:Path` is only validated in this slice; S3 starts using it.
- **`Common/StartupChecks`**, run outside Development before the app accepts requests. It collects every failure, logs one `Critical` entry, and throws `InvalidOperationException` whose message begins `Startup checks failed:` followed by one line per failure. Messages name the key or folder and never contain a connection string, password or token. Checks:
  1. `ConnectionStrings:Default` is present, does not contain `REPLACE`, and does not name `(localdb)`.
  2. `Site:CanonicalOrigin` is an absolute `https` origin with no path, query or trailing content.
  3. `Admin:Hosts` has at least one entry. No `Site:RedirectHosts` entry equals the canonical host or an admin host.
  4. `DataProtection:KeyPath` and `Media:Path` are set, contain no `REPLACE`, resolve to two different folders, neither inside the web root; each is created if missing and passes a write probe (create and delete a temporary file).
  5. Every `ForwardedHeaders` entry parses.
  6. The database answers (`CanConnectAsync`), and `GetPendingMigrationsAsync` is empty; otherwise the message lists the pending migration names and says to import `schema.sql`.
  A blank `Internal:JobToken` is a warning, not a failure.
- **`/healthz`** gains a hand-written database check (`CanConnectAsync`; no health-check package): 200 `Healthy` or 503.
- **`GET /internal/diag`**, so the hosting unknowns can be read on the real host, where logs are hard to reach. Answers only when `Internal:JobToken` is at least 32 characters and the request header `X-Internal-Token` equals it (fixed-time comparison); otherwise the ordinary 404. Plain text, `Cache-Control: no-store`. Lines: environment name; request scheme and host; connection remote address and whether it is trusted; whether `X-Forwarded-Proto`, `X-Forwarded-For` and `CF-Connecting-IP` are present, with their values; the resolved client address; `Site:LaunchApproved` and whether this response is indexable; resolved key and media folders and whether each is writable; applied migration count and pending count. The runbook's smoke test reads these labels, so use them exactly: `scheme: https`, `remote trusted: yes|no`, `client address: …`, `key folder: … (writable|not writable)`, `media folder: … (writable|not writable)`, `pending: N`. No configuration value other than those. S6 reuses the same header and token for `/internal/run/{job}`.

### D1.5 Indexing policy

New key: `Site:LaunchApproved` (bool, default `false`; `false` in `appsettings.Production.json`).

- `Common/IndexingPolicy`: a response is **indexable** only when the environment is Production, `Site:LaunchApproved` is `true`, and the request host equals the host of `Site:CanonicalOrigin`. So Development, the unlaunched production site, the admin host and `*.siteasp.net` are never indexable.
- Not indexable: every response (pages, redirects, 404s, static assets) carries `X-Robots-Tag: noindex, nofollow`; every page has exactly one `<meta name="robots" content="noindex">` (`App.razor`'s environment test is replaced by the policy; `PageHead` adds a page-level `noindex` only when the response is otherwise indexable); `GET /robots.txt` is `User-agent: *` / `Disallow: /`.
- Indexable: no `X-Robots-Tag`; no robots meta except on pages that ask for it (404, error, later `/thanks`); `robots.txt` is `User-agent: *` with `Disallow: /thanks/`, `/admin`, `/account`, `/internal`. S10 adds the `Sitemap:` line and must serve the sitemap only when indexable.
- Canonical links are unchanged (always on `Site:CanonicalOrigin`).
- Known trade-off, accepted: with `Disallow: /` a compliant crawler does not fetch pages, so it never reads the `noindex`; a URL linked from elsewhere can still be listed by address alone. Before launch, keeping unapproved content (no phone, draft privacy text) from being fetched by any robot matters more. Launch is one switch that removes both.

### Tests

Add a `ProductionSiteFactory` (environment `Production`; LocalDB database created and migrated by the test before the host starts; key and media folders in a temporary directory; a known `Internal:JobToken`; base address `https://www.beautifuldayrealty.com`). TestServer has no remote address, so the test project (not the app) supplies one through a startup filter driven by a test-only header.

### Acceptance

Seeding

- Production factory on an empty, migrated database: `GET /` is 200 and shows the home headline; every S2 route is 200; the settings row has `SearchBaseUrl = https://search.beautifuldayrealty.com`.
- Production start against a database with a pending migration, and against one that does not answer: the host fails to start; the exception message begins `Startup checks failed:`, names the pending migration, and contains no part of the connection string (test).
- Running the seed twice changes nothing (row counts and every row's text equal). After editing a block's text, a page title, a setting, blanking a block and unpublishing a page, a further seed run leaves each exactly as edited (test).
- After deleting every `Faq` row, a further seed run inserts none. On a database that already has FAQs and no `SeedSet` row (the pre-D1 shape), the run inserts none and records `faq-1` (tests).
- A block key added to the seed after first run is inserted on the next run without touching existing rows (unit test with a seed double).
- No code path outside Development calls `Migrate`/`MigrateAsync` (guard test over the source).

Hosts

- Production: `GET http://beautifuldayrealty.com/buy?a=1&b=%20x` → 301, `Location` exactly `https://www.beautifuldayrealty.com/buy?a=1&b=%20x`; the same for `https://` and for `/`; a POST → 308. Host matching ignores case and port.
- Production: `www`, `admin.beautifuldayrealty.com` and `site115684.siteasp.net` never receive a host redirect. `https://site115684.siteasp.net/buy` is 200 with canonical `https://www.beautifuldayrealty.com/buy`.
- Production, host `admin.beautifuldayrealty.com`: `/`, `/buy`, `/contact`, `/admin`, `/account/login` and `/internal/diag` are 404; for the first three the body is exactly `Not found` with no `<html>`; `/healthz` is 200; `/robots.txt` is `Disallow: /`; the stylesheet, both fonts and the logo are 200.
- Development: the admin-only gate and the canonical redirect have no effect (existing 114 + 25 tests pass unchanged).

Proxy, HTTPS, HSTS

- `TrustedProxies`: `104.16.0.1`, its IPv4-mapped IPv6 form and `2606:4700::1` are trusted with the Production settings; `8.8.8.8`, `127.0.0.1` and `::1` are not (unit test).
- `ClientAddress`: trusted remote + valid header → header address; untrusted remote + header → remote; trusted remote + missing, malformed or multi-valued header → remote; `X-Forwarded-For` alone never changes the result (unit test).
- Production, plain-HTTP request to `www` from an untrusted address: 308 to the same URL on `https` (no port in `Location`). The same request from a trusted address with `X-Forwarded-Proto: https`: 200, no redirect. From an **untrusted** address with `X-Forwarded-Proto: https`: still 308. HTTPS request from a trusted address with `X-Forwarded-Proto: http`: 308 once; following it with `X-Forwarded-Proto: https` gives 200.
- HTTPS responses on `www` carry `Strict-Transport-Security: max-age=2592000` with no `includeSubDomains`. With `Security:HttpsRedirect=false` and `Security:Hsts=false` neither the redirect nor the header occurs.

Startup checks and diagnostics

- For each of checks 1–5, a Production factory with that one fault fails to start and the message names the faulty key; with two faults both are listed (tests). A key or media folder that does not exist is created; one that cannot be written fails.
- With `DataProtection:KeyPath` set, a key file exists in that folder after the first request that needs one, and a second host started on the same folder can read an antiforgery token issued by the first (test).
- `/healthz` is 200 with the database up and 503 after the test drops it.
- `/internal/diag`: 404 with no header, a wrong header, or a configured token shorter than 32 characters; 200 `text/plain` with the right header, containing the scheme, the resolved client address and `pending: 0`, and not containing the connection string, the token, `Password` or `User Id`.

Indexing

- Production, `Site:LaunchApproved` absent or `false`: on `/`, `/buy`, a 404, the apex 301, `/css/site.css` (fingerprinted URL) and `/healthz` the response has `X-Robots-Tag: noindex, nofollow`; each page has exactly one robots meta; `/robots.txt` body is exactly `User-agent: *` and `Disallow: /`.
- Production, `Site:LaunchApproved=true`, host `www`: no `X-Robots-Tag`; `/` and `/buy` have no robots meta; the 404 page has one; `/robots.txt` lists the four disallowed prefixes and not `Disallow: /` alone. Same settings, hosts `admin.beautifuldayrealty.com` and `site115684.siteasp.net`: header present and `robots.txt` is `Disallow: /`.
- Development with `Site:LaunchApproved=true`: still not indexable.

Hygiene and publish

- Guard tests: no `appsettings*.json` under `src/` contains `Password=`, `User Id=` or `databaseasp.net`; `appsettings.json` names `(localdb)`; `appsettings.Production.json` contains no `REPLACE`.
- `dotnet publish -c Release` to a local folder (no profile, nothing uploaded): the output has `appsettings.Production.json`, no `appsettings.Local.json`, no `App_Data` folder (recorded in the report).
- `scripts\make-schema.ps1` output includes `AddSeedSet` and no `INSERT` into a content table (the script carries schema only).
- Zero warnings; all earlier tests still pass; the axe sweep is unchanged.
- The report lists anything observed that contradicts the runbook, and confirms no secret was written to any tracked file or to the report.

Out of scope: Identity, admin pages, uploads, the sitemap, CSP and other security headers, `web.config`, any deploy. If Let's Encrypt renewal turns out to need the application to serve `/.well-known/acme-challenge/` (runbook 1.4), stop and ask.

---

## S3. Admin sign-in, settings, content and media

Built on D1: data-protection persistence, the admin-only host gate, `Media:Path` validation and the startup checks already exist; this slice extends them (allow `/media/` and redirect `/` to `/admin` on the admin-only host; `/admin` and `/account` are 404 on every other host; first-admin bootstrap runs after the seed in every environment).

Scope: Identity (role `Admin`), first-admin bootstrap from configuration, admin-host restriction for `/admin` and `/account`, sign-in/out, change password; static SSR editors for **Site settings**, **Pages**, **Content** blocks (grouped by page) and **FAQs**; dashboard with the launch-gate checklist (BD section 10); cache invalidation on save; `admin.css`. Media pipeline: upload validation (jpg, png, webp; magic bytes; 15 MB), EXIF stripped, WebP derivatives at 480/800/1200/1600/2000 px with **SkiaSharp** (added here), alt text or "decorative" required; `/media/{name}`; hero image selection on `SitePage`; `Hero` emits `srcset` with dimensions.

Acceptance:

- `/admin` on a non-admin host is 404; unauthenticated on the admin host redirects to sign-in; lockout after repeated failures; all admin POSTs carry antiforgery.
- Editing the phone, hours, a headline or a page title changes the public site without a restart. `SearchBaseUrl` refuses anything that is not an `https` origin without path.
- Upload rejects non-images and oversize files; an accepted photo yields derivatives no wider than the original; saving without alt text or the decorative tick is refused.
- With a hero image set, the page uses the split hero; with none, the text-only hero (no placeholder image).
- The checklist shows "not ready to launch" on a fresh database and lists each open gate.
- Admin pages work with scripting disabled and at phone width.

## V1. Visual fidelity (home page and shell)

Starts only after S3 has landed (it needs the media pipeline, the admin editors and SkiaSharp). Inputs, in order of authority: the owner's homepage corrections of 2026-12-08 (`DESIGN_DECISIONS.md`, "Visual fidelity"), then `docs/beautiful-day-visual-handoff/` (README, `home-reference.html`, `team-reference.html`, `visual-reference.css`), then the spec. Open both reference pages in a browser before writing any CSS. The reference folder is read-only and is never shipped; its placeholder captions never appear on the site. `docs/PHOTO_CREDITS.md` governs every photograph.

This slice changes appearance and home-page copy. It does not change routes, forms, `LiveRoutes` rules, SEO titles, the logo file or the `:root` token block (the token-equality test stays). New CSS uses existing tokens; sizes taken from the reference are written as component values, not new tokens. No JavaScript.

Measured starting point (live site against the reference, 2026-12-08), so the implementer knows what is wrong today:

| Area | Live site | Target |
| --- | --- | --- |
| Header | 152 px tall at 1440; logo 240 px wide; nav centred; button "Contact" wraps to a second row at 390 (header 168 px) | 96–104 px; logo 168 px; nav right-aligned beside the button; one row at 390 |
| Hero | Text only, inside the container, `h1` 86 px on two lines, one button "Let's Talk" | Full-bleed 46/54 split with photograph, eyebrow, three-line `h1` 48–80 px with italic last line, two buttons |
| Trust strip | 205 px tall, left-aligned `h2` plus sentence | 64–80 px, one centred line |
| Services | Four white text cards, 84 px tall, border, radius and shadow, no image | Three image-first cards, no border, no shadow |
| Closing band | Left-aligned | Centred |
| Footer | One "Explore" list mixing services and legal links; logo 240 px | Services and Company columns; legal links in the bottom row; logo 168 px |
| Italic | No italic face loaded; any `<em>` heading would be a synthesised slant | Real Cormorant Garamond italic |

### V1.1 Fonts

- Add **`src/BeautifulDay.Web/wwwroot/fonts/cormorant-garamond-italic.woff2`**: Cormorant Garamond Italic, variable `wght` 300–700, Latin subset. Source: the same one used in S0 for the upright file (the Latin block Google Fonts serves for `Cormorant Garamond` italic, or `ofl/cormorantgaramond/CormorantGaramond-Italic[wght].ttf` from the `google/fonts` repository, subset and converted with a throwaway tool). The existing `OFL-CormorantGaramond.txt` covers it. **This is a network download: ask the owner before fetching it** and record source, size and weight range in the report. Fallback if no variable italic can be obtained: static italic 500 and 600 files, one `@font-face` each.
- `site.css`: add `@font-face { font-family: 'Cormorant Garamond'; font-style: italic; src: url('/fonts/cormorant-garamond-italic.woff2') format('woff2'); font-weight: 300 700; font-display: swap; }`, add `font-style: normal` to the two existing rules, and change `html { font-synthesis-weight: none; }` to `html { font-synthesis: none; }` so a missing italic shows as upright instead of a fake slant.
- Preload the italic file on `/` only (it is in the `h1`). Budget: three font files, at most 160 KB together (`ARCHITECTURE.md` 1.2 is amended to say three). Extend the S0 font test to the third file.
- Italic is used only inside headings, as `<em>`, weight 600 (500 allowed). Body copy never uses Cormorant italic.

### V1.2 Header (`SiteHeader`, `SiteNav`, `SiteNavItems`)

- Black, `min-height: 6.25rem` (100 px) from 64rem up, `padding-block: var(--space-2)`; below 64rem `min-height: 5rem`. Keep the bottom hairline in `--charcoal`.
- Logo: the unchanged file, `width: 168px` from 48rem up (renders 168 × 83), `140px` below, `120px` below 22.5rem. Remove the `clamp(150px,20vw,240px)` rule for the header and footer. The file's own black margin is not cropped; "less whitespace" is achieved by the smaller header padding.
- Navigation items, in this order: **Buy** `/buy`, **Sell** `/sell`, **Relocate** `/relocate`, **Rentals** `/rentals`, **Explore**, **Our Team** `/our-team`; then the button **Contact** `/contact` (ivory on black, the existing `.surface-dark .button`). `Communities` is renamed **Explore** in the header only. **Guides** leaves the header and lives in the footer. **Explore** links to `/communities` when that route is live, otherwise to `/guides` when that is live, otherwise it is not rendered. Every item still obeys `LiveRoutes`: an item whose target is not live is not rendered (`DESIGN_DECISIONS.md`, V-3). No "Search Homes" item in the header (S8 is amended).
- Layout from 64rem up: logo left; nav list and button grouped at the right (`margin-left: auto`), list `gap: 26px`, links `font-size: .9375rem; font-weight: 500`, no wrapping. All six items plus the button fit at 1024 (check with every route live in a test database).
- Below 64rem: one row: logo left, then **Contact** button and the `<details>` **Menu** summary at the right. Both controls stay 48 px tall. Below 22.5rem their inline padding drops to `var(--space-3)` so the row still fits at 320. The open menu panel is unchanged.
- `aria-current="page"` styling and focus rings unchanged.

### V1.3 Hero (`Hero.razor`, `Home.razor`)

New parameters on `Hero`: `Eyebrow` (exists), `EmphasiseLastLine` (bool). The headline text may contain line breaks; `Hero` renders each line as `<span class="hero__line">` (display block) separated by a space, and wraps the last line in `<em>` when `EmphasiseLastLine` is set. The home `h1` therefore reads, to assistive technology and to the existing tagline test after whitespace is normalised, "Every beautiful day begins with home."

Home hero content:

| Part | Value |
| --- | --- |
| Eyebrow | `Rooted in South Louisiana` (uppercased by CSS) |
| `h1` | `Every beautiful` / `day begins` / *`with home.`* (third line italic) |
| Body | `Local knowledge. Personal guidance. A real estate experience centered around you.` |
| Primary button (black) | **Find Your Home** → the search home link when one can be built (S8 present and `SearchBaseUrl` not blank); otherwise `/buy`. In this slice it is always `/buy` |
| Secondary button (outlined) | **Let’s Talk About Selling** → `/sell` |
| Photograph | Slot H1 in `PHOTO_CREDITS.md`, `SitePage("home").HeroMediaId`, `loading="eager"`, `fetchpriority="high"`, `srcset` from the media pipeline, `sizes="(min-width: 48rem) 54vw, 100vw"`, alt text from the `Media` row |

The former hero button "Let’s Talk" → `/contact` is removed (the header carries Contact).

CSS for the split hero (`.hero--split`), which applies to every page that has a hero image:

- The section is full-bleed: no `.container`, no `.section` padding. `display: grid; grid-template-columns: 46fr 54fr; min-height: clamp(600px, 42vw, 760px)` from 48rem up.
- Text panel: ivory, `display: flex; flex-direction: column; justify-content: center; align-items: flex-start; padding: 72px clamp(32px, 6vw, 96px)`; between 48rem and 64rem `padding: 48px 32px`. Body paragraph `max-width: 470px`.
- Photo panel: `position: relative; overflow: hidden; min-width: 0`; the `img` is `width: 100%; height: 100%; object-fit: cover` and touches the top, right and bottom edges of the section. No overlay, no text on the photo, no rounded corners, no caption.
- Below 48rem: one column, text first, then the photo at `aspect-ratio: 4/3`; text panel `padding: 48px var(--gutter)`; both buttons full width, stacked, primary first.
- All heroes: `h1 { font-size: clamp(3rem, 5.1vw, 5rem); letter-spacing: -.035em; }` (48–80 px), weight 600, line-height 1.08. Eyebrow: `font-size: .75rem; letter-spacing: .16em; font-weight: 600; color: var(--muted); margin-bottom: 22px`.
- `.hero--text` (no image) is unchanged. On `/` that state is a defect (V1 acceptance and gate G9), not a design.

### V1.4 Trust strip

Replace the slim `ContentSection` on home with a `TrustStrip` component: `<div class="trust-strip surface-taupe"><p>…</p></div>`, one centred line from block `home.2.line`: `Locally Owned · Personal Service · South Louisiana Expertise`. `padding: 20px var(--gutter); font-size: .9375rem; text-align: center; margin: 0` giving 64–80 px tall on desktop; it may wrap to two lines at 390. It is a paragraph, not a heading. It sits directly under the hero with no gap.

### V1.5 Service cards (`ImageTile`, `Home.razor`)

- Section intro (new `SectionIntro` component, also used by S4, S5 and S7): centred, `max-width: 740px; margin: 0 auto 40px`, optional eyebrow, `h2`, optional paragraph. Home services intro is the `h2` **Your next chapter starts here.** only.
- **Three** cards, in this order, each rendered only when its route is live **and** it has a photograph:

  | Card | Title (`h3`) | Text | Link label | Target | Photo slot |
  | --- | --- | --- | --- | --- | --- |
  | Buy | Buying a Home | Find a place that feels like home. | Explore Buying | `/buy` | S1 |
  | Sell | Selling Your Home | Make your next move with confidence. | Explore Selling | `/sell` | S2 |
  | Relocate | Relocating Here | Get to know South Louisiana. | Explore Relocation | `/relocate` | S3 |

  Rentals has no card on home; it stays in the header and footer.
- `ImageTile` (replaces `ServiceCard` on home; `ServiceCard` is deleted if nothing else uses it): `<li class="tile">` containing the image, `h3`, paragraph and one underlined text link (`font-weight: 600; text-underline-offset: 4px`). Parameters: `Title`, `Text`, `LinkLabel`, `Href`, `Media`, `Ratio` (`4/5` default, `4/3`), `Centered` (team). The image is `object-fit: cover` in a box of the given `aspect-ratio`, `loading="lazy"`, with `width`/`height` attributes and `srcset`. The image is not a second link (one link per card; the link text names its destination).
- No border, no radius, no shadow, no white card background: the `.card` class is not used here. `h3 { font-size: 1.875rem; margin: 20px 0 10px }`, paragraph `font-size: 1rem`.
- Grid `.tile-grid`: `gap: 28px`; one column below 48rem with the photo box at `4/3`; three columns from 48rem with the box at `4/5`. A four-item variant (`.tile-grid--four`, used by S5): one column, two from 48rem, four from 64rem.
- Section padding: `88px` block from 48rem, `56px` below (component value on `.section--v1`, applied to the home sections; inner pages keep `--section`).
- Card photos come from `SitePage.CardMediaId` (new nullable column, migration) on the `buy`, `sell` and `relocate` pages, falling back to that page's `HeroMediaId`. Admin page editor gains a "Card image" picker beside the hero picker.

### V1.6 Sections 4–8 of home, and the pages built later

V1 delivers the shared pieces (`SectionIntro`, `ImageTile`, `.tile-grid`, `.split-feature`) and their CSS so that S4, S5 and S7 only compose them. In this slice home sections 4–8 still render only as marked drafts in Development (their data does not exist yet); give the drafts the new `SectionIntro` styling and nothing else. Layout these later slices must follow (they are amended below):

- **Karly feature** (home 4, S4): taupe section; `.split-feature` two equal columns, `gap: 64px`, centred vertically, portrait left at `4/5`, text right: eyebrow `Meet your local broker`, `h2`, body, button **Meet Our Team**. One column below 48rem (`gap: 28px`, photo first).
- **Agent cards** (home 5 and `/our-team`, S4): ivory section; intro with eyebrow `The people behind Beautiful Day` and `h2` `Real people.` / *`Real connections.`* (second line italic, line break as in the hero); three equal columns from 48rem, one below; each card centred: portrait at `3/4`, name (`h3`), role in `--muted` at `.9375rem`, outlined button **Meet {first name}** to the profile. `/our-team` is this section followed by the closing band.
- **Community tiles** (home 6, S5): taupe section, `.tile-grid--four`, photo `4/3`, name, the community's own summary line, link **Explore {name}**.
- **Guide tiles** (home 7, S7): ivory section, three columns, photo `4/3`, title, summary, link **Read Guide** with the guide title as visually hidden text.
- **Testimonials** (home 8): unchanged rule; renders only with published, permitted reviews.

### V1.7 Closing band (`ClosingBand`)

Black, centred: `text-align: center; padding: 72px 24px`; content `max-width: 740px; margin-inline: auto`; `.actions { justify-content: center }`; ivory button. Copy stays the seeded `home.9.*` ("Let’s talk about what comes next." …) with **Contact Us** → `/contact`; the reference's closing headline is not used because it repeats the services heading. Applies on every page that has a closing band.

### V1.8 Footer (`SiteFooter`)

Black, `padding-block: 40px` top row, hairline top border in `--charcoal`. From 48rem a four-part grid `2fr 1fr 1fr 1fr`; one column below.

1. Brand: logo (168 px, `alt=""`) and `NapBlock` (unchanged rules: blank or unverified facts render nothing).
2. `<nav aria-label="Services">`, title **Services**: Buy, Sell, Relocate, Rentals.
3. `<nav aria-label="Company">`, title **Company**: Our Team, Communities, Guides, Contact.
4. **Follow**, only when a social address is set (unchanged).

Bottom row (`.site-footer__legal`, hairline above, `--silver`, `font-size: var(--text-sm)`): Equal Housing statement and licence text when set, then `<nav aria-label="Legal">` with **Privacy Policy** and **Accessibility** inline. Every link obeys `LiveRoutes`; a column with no live link is not rendered. Footer links keep a 24 px minimum target height with spacing (WCAG 2.5.8).

### V1.9 Copy and data

Fresh databases: change `Data/Seed/content.json`:

| Key | Change |
| --- | --- |
| `home.1.eyebrow` | new: `Rooted in South Louisiana` |
| `home.1.headline` | `Every beautiful\nday begins\nwith home.` (line breaks only; same words) |
| `home.1.body` | `Local knowledge. Personal guidance. A real estate experience centered around you.` |
| `home.2.line` | new: `Locally Owned · Personal Service · South Louisiana Expertise` |
| `home.2.headline`, `home.2.body`, `home.3.body` | removed (no longer rendered) |
| `home.3.buy.title` / `.text` / `.link`, same for `sell` and `relocate` | new, values in V1.5 |

Existing databases (production is already seeded, and the seeder only inserts missing keys): add **content update sets**. `Data/Seed/content-updates.json` holds ordered sets, each `{ "id": "content-2", "changes": [ { "key", "from", "to" } | { "key", "from", "delete": true } ] }`. At startup, after the normal seed, for each set whose id has no `SeedSet` row: apply each change **only if the stored text still equals `from`** (so an editor's wording is never overwritten or deleted), then record the `SeedSet` row. New keys need no entry (the normal seed inserts them). Set `content-2` carries the `home.1.headline` and `home.1.body` changes and the three deletions. The spec-comparison test from S2 gets an explicit, listed exception for the keys in the table above, citing `DESIGN_DECISIONS.md` V-1.

Schema (one migration): `SitePage.CardMediaId`; provenance columns on `Media`: `Source` (`Unknown` = 0, `OwnerSupplied`, `Commissioned`, `Stock`), `Credit` (200), `SourceUrl` (500), `License` (100), `AcquiredOn` (date), `RightsNote` (500). Admin upload and edit: `Source` is required; `Stock` also requires `Credit`, an https `SourceUrl`, `License` and `AcquiredOn`. The dashboard lists any `Media` in use whose `Source` is `Unknown`.

### V1.10 Photographs (approved downloads)

The owner approved (2026-12-08) using free stock under the **Unsplash License** or **Pexels License** for every slot that does not show an agent, with credits recorded. In this slice the implementer downloads the four home photographs (slots H1, S1, S2, S3 in `PHOTO_CREDITS.md`), following the selection rules there, and:

1. Saves each, resized to at most 2400 px on the long edge (JPEG, quality about 85, EXIF stripped), as `src/BeautifulDay.Web/Data/Seed/photos/{slot}-{short-name}.jpg`, copied to the output and publish folders.
2. Describes each in `Data/Seed/photos.json`: `slot`, `file`, `alt`, `credit`, `sourceUrl` (the photo's page, not a CDN address), `license`, `acquiredOn`, `rightsNote`.
3. Adds one row per photo to the ledger in `docs/PHOTO_CREDITS.md`.
4. Extends the seeder with a **photo seed set** (`photos-1`, a `SeedSet` marker, same once-only behaviour as FAQs): for each entry it runs the S3 media pipeline on the file (derivatives into `Media:Path`), creates the `Media` row with `Source = Stock` and the provenance fields, and assigns it to its slot **only if that slot is empty**. A photo replaced or removed in admin does not come back.

Nothing is fetched from another origin at run time; the photos are served from `/media/` like any upload. If a suitable photograph cannot be found for a slot, stop and report: a missing photograph is a blocker for this slice, not something to cover with a coloured block, an illustration or a generated image.

### Tests

- Home, fresh database with photo seed applied: exactly one `h1` whose normalised text is the tagline and whose last `span` is inside `em`; eyebrow text; the hero has one `img` with non-empty `alt`, `width`, `height` and `srcset`; buttons are exactly `Find Your Home → /buy` and `Let’s Talk About Selling → /sell`; trust line text; exactly three tiles with the titles, link labels and targets in V1.5, each with an `img`.
- No empty image box: no element with class `tile` or `hero--split` lacks an `img`; the strings "Approved photography required" and "Visual reference only" appear nowhere in rendered pages or under `src/`.
- With the home hero image cleared: home renders the text-only hero and the dashboard checklist shows gate G9 open. With a card image and hero image cleared on `/sell`: two tiles render.
- Header: nav order and labels; no item for a route that is not live; `Explore` target follows the rule in V1.2 (three cases); no "Guides" or "Search Homes" in the header. Footer: Services and Company navs with the right members; Privacy and Accessibility appear only inside the Legal nav.
- Content update set: applied once; a block edited by an admin is left alone; a second startup changes nothing.
- Photo seed: every file under `Data/Seed/photos/` has a `photos.json` entry with all provenance fields non-blank and a row naming the file in `docs/PHOTO_CREDITS.md`; seeding twice creates no second `Media` row; a slot filled by an admin is not overwritten.
- Fonts: three WOFF2 files, total at most 160 KB; `site.css` has an italic `@font-face` for Cormorant Garamond and `font-synthesis: none`.
- All existing tests stay green (token equality, no colour literal outside `:root`, no off-origin request, no `@rendermode`, no phone or address literal, internal links return 200, one `h1`, ordered headings). Axe sweep over every public route: zero violations.

### Acceptance

- Build with zero warnings; all tests pass; the migration applies to an empty LocalDB and to a copy of a database seeded before this slice (copy changes arrive through `content-2`, photos through `photos-1`).
- **Screenshot comparison.** Run the real site (Development, seeded) and serve the reference folder locally. Capture full-page screenshots of `/` at **1920, 1440, 768 and 390** CSS px and of `home-reference.html` at the same widths; put them side by side in the report. Also capture 1024 and 320 for the overflow check. Check and state each of: header height (96–104 px at 1440 and 1920) and logo size; nav on one row, right-aligned; hero split 46/54 (±1 %) with the photo touching the viewport's right edge and the hero's top and bottom; hero height at least 600 px; `h1` on three lines with the third italic at 1920, 1440 and 768, natural wrapping at 390; computed `h1` size between 48 and 80 px; both buttons, black then outlined; trust strip 64–80 px tall at 1440 and directly under the hero; three equal image-first cards with `4/5` photos and no border or shadow; centred closing band; footer columns and bottom legal row. List every remaining difference from the reference and why (expected ones are in `DESIGN_DECISIONS.md` V-9).
- At 390: hero stacks text then photo (`4/3`); both buttons full width; header on one row with logo, Contact and Menu; menu opens by keyboard.
- No horizontal scrolling at 1920, 1440, 1024, 768, 390 and 320, and at 200 % text size (`scrollWidth` equals `clientWidth`).
- Fonts: the browser reports `Cormorant Garamond` normal and italic and `DM Sans` as loaded on `/`; the italic line is a true italic (not slanted roman); no request leaves the origin.
- WCAG 2.2 AA: axe zero violations; text contrast at least 4.5:1 (3:1 for large text) in every state, including outlined buttons and the header links on black; focus ring visible on every control on ivory, taupe and black; targets at least 24 px; reading and tab order follow the visual order at all widths; reduced motion respected.
- Performance: CSS at most 35 KB compressed; hero image at most 140 KB at mobile width; CLS at most 0.05 on `/` (image dimensions set, italic preloaded).
- Inner pages (`/buy`, `/sell`, `/relocate`, `/rentals`, `/contact`, form pages, `/privacy`, `/accessibility`, 404) are checked at 1440 and 390 for regressions from the shared header, hero, closing band and footer changes (screenshots in the report).
- The report lists changed files, the four photographs with their credits, the font source, deviations, and missing assets. **No deploy**; the owner reviews the screenshots first.

Out of scope: `/our-team`, communities and guides pages (S4, S5, S7 build them to V1.6), the search link (S8), any new page, any animation.


## S4. Team

**Detailed design: `S4_TEAM_DESIGN.md` (2026-12-08). Build from it; where it and the text below disagree, it wins.** What it changes here: `Agent.Bio` is seeded blank (the `bio` text in `agents.json` is not imported; a blank bio renders nothing); `Agent` gains `ProfilePhotoMedia` (optional larger portrait) and `Media` gains a focal point (`FocusX`, `FocusY`); portraits are uploaded in admin and are never committed or seeded; the profile carries `Person` and `BreadcrumbList` JSON-LD from this slice (S10 extends the same builder); the `/our-team` meta description never names an agent who is not public; the draft preview keeps the text-only home drafts and does not render unapproved agents.

Scope: `Agent` (+ migration); seeder reads the embedded `agents.json` per BD section 4; `/our-team` and `/our-team/{slug}` per the spec (the inquiry form section arrives in S6; until then the profile shows sections 1 and 2 and "Connect With {name}" links to `/contact?agent={slug}`); home sections 4 and 5; admin editor with photo, order, **approve** (with the confirmation screen) and **verify phone**; `AgentCard`; `LiveRoutes` and nav updated.

Acceptance:

- Fresh database: all three agents exist, none approved; `/our-team` and all three profile URLs are 404; "Our Team" is in no nav, footer or sitemap; no agent name appears on any public page (test).
- Approving Karly alone makes `/our-team`, her profile and home "Meet Karly" live; home agent cards stay hidden until a second agent is approved. Order is Karly, Angela, Sarah.
- A phone renders only when `PhoneVerified`; an agent email never renders; Sarah has no phone stored; an agent with no areas shows no service-areas section; an agent with no photo shows no image element.
- No statistic field, column or section exists (test: the `Agent` entity has only the properties in BD section 4).
- Unapproving an agent returns the profile to 404 and removes the card.

**Amended by V1** (these replace anything above that disagrees): `/our-team`, the home Karly feature and the home agent cards follow V1.6 and `team-reference.html`, built from `SectionIntro`, `ImageTile` and `.split-feature`. Seed `home.4.eyebrow` ("Meet your local broker") and `home.5.eyebrow` ("The people behind Beautiful Day"). **An agent cannot be approved without a portrait** whose `Media.Source` is `OwnerSupplied` or `Commissioned` (never `Stock`); so the rule "an agent with no photo shows no image element" now applies only to drafts. The Karly feature uses her portrait at `4/5` (`object-position: center top`). Acceptance adds: screenshots of `/our-team` at 1920, 1440, 768 and 390 beside `team-reference.html` (centred two-line heading with italic second line, three `3/4` portraits from 768 up, names, roles, outlined buttons, black closing band), no horizontal overflow, axe clean. With one approved agent the grid shows one card, left-aligned in the three-column track; no empty placeholders.

## S5. Communities

**Detailed design: `S5_COMMUNITIES_DESIGN.md` (2026-12-08). Build from it; where it and the text below disagree, it wins.** What it changes here: **no migration and no `Area` table** (a community is a `SitePage` row `community-{slug}` plus content blocks); **text-first**: no photograph is required to publish, text tiles replace photo tiles until verified local photographs exist, and nothing is downloaded (the `photos-2` / C1–C4 stock step is withdrawn); Houma, Bayou Cane and Thibodaux are seeded **published**, West End unpublished; the home band is photo tiles only when Houma, Thibodaux and the region photograph all exist, otherwise text entries; built after S6.

Scope: `Area` (+ migration); seed the four communities **unpublished** with the spec's copy (West End hero line per `DESIGN_DECISIONS.md`); `/communities`, `/communities/{slug}`; home section 6; shared blocks `community.2.*` and `community.3.*`; admin editor with the fair-housing reminder and image; `CommunityCard`.

Acceptance:

- Fresh database: `/communities` and the four slugs are 404 and unlinked; publishing one makes the index, that page and the home grid live.
- No search link appears on a community page in this slice.
- Seeded community copy contains no school ranking, safety or demographic wording (banned-phrase test over the seed).
- Slugs are the spec's and do not change when the name is edited.

**Amended by V1:** community cards use `ImageTile` at `4/3` in `.tile-grid--four` (V1.6). A community cannot be published without an image (slots C1–C4 in `PHOTO_CREDITS.md`; stock allowed under its rules, downloaded in this slice through a `photos-2` seed set). The header item is labelled "Explore" (V1.2). Screenshot comparison of the home community section against the reference at 1920, 1440, 768 and 390.

## S6. Lead capture

**Detailed design: `S6_LEAD_CAPTURE_DESIGN.md` (2026-12-08). Build from it; where it and the text below disagree, it wins.** What it changes here: built **first** of the remaining slices; the only migration that remains (`AddLeads`: `Leads`, `OutboxEmails`), **optional at startup** so the release starts before the import (forms stay off until then); **four forms** (no separate agent-profile form: "Connect" links to `/contact?agent={slug}`); no IP hash is stored; outbox rows hold no message text; no outbox row is created while mail is not configured; suspected spam is stored, never discarded; rate limit 10 posts per address per 10 minutes; one shared acknowledgement text, off by default; the privacy draft is replaced by update set `content-7`.

Scope: `LeadGuard`, email senders and outbox in `Common/`; the rate limiter partitions by `ClientAddress` (D1) and `/internal/run/outbox` uses D1's `X-Internal-Token` check; `Lead`, `OutboxEmail` (+ migration); outbox background service and `/internal/run/outbox`; shared `LeadForm` parts and `ErrorSummary`; the five forms in BD section 5 (not newsletter) on `/contact`, `/home-valuation`, `/showing`, `/relocation-guide` and agent profiles; `?interest=` and `?agent=` preselection; `/thanks/{kind}` with the spec's success copy; acknowledgement emails (off by default); rate limiter; admin leads inbox, CSV export and dashboard counts.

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

**Detailed design: `S7_GUIDES_DESIGN.md` (2026-12-08). Build from it; where it and the text below disagree, it wins.** What it changes here: **no migration and no `Guide` / `GuideSource` tables** (a guide is a `SitePage` row `guide-{slug}` plus content blocks); the six article drafts, with candidate official source addresses, are in the design document and are seeded **unpublished**; a guide is public only when published, reviewed (date) and every source has an https address; every guide page carries a "general information, not advice" notice; no photographs (text entries on the index and on home); an admin preview page; author seeded as the firm.

Scope: `Guide`, `GuideSource` (+ migration); seed the six guides unpublished (spec sections 6 and 9); `/guides`, `/guides/{slug}` (70ch article column, author and reviewed date, sources panel, related guides, CTA); home section 7 and the "Read Our Guides" CTAs; admin editor; `GuideCard`; print stylesheet for guide pages.

Acceptance:

- Fresh database: `/guides` and all six slugs are 404 and unlinked; no "Read Our Guides" CTA exists anywhere.
- A guide cannot be published without a reviewed date and a URL on every source; once published it shows author, "Reviewed {month year}" and its sources, each external link naming its destination.
- The newsletter section of `/guides` is absent (S11).
- Seeded bodies contain no premium figures, percentages or "does not flood" statements (review noted in the report).

**Amended by V1:** `Guide.CardMediaId`; guide cards use `ImageTile` at `4/3`, three columns (V1.6). A guide cannot be published without a card image (slots G1–G6; stock allowed, `photos-3` seed set). "Guides" is linked from the footer Company column and from "Explore" when no community is live, not from the header. Screenshot comparison of the home guides section at the four widths.

## S8. Search links

**Detailed design: `S8_SEARCH_LINKS_DESIGN.md` (2026-12-08). Build from it; where it and the text below disagree, it wins.** What it changes here: no migration; `docs/contracts/SEARCH_URL_CONTRACT.md` is now the frozen version 1; `Search:DefaultBaseUrl` for Production becomes **blank** (the search service is not live), so a fresh production database has no search link; a community's query lives in block `community-{slug}.search` and is re-validated on every read; `returnUrl` carries the page path only; `Common/SearchLinks.cs` is replaced by `SearchContract/`; the end-to-end check is deferred to gate G8.

Scope: `SearchContract/SearchLinkBuilder` and `SearchQueryWriter` written from the contract (version 1); **Search Homes** in the header, home hero, `/buy` hero and 404 page; **Search {Community} Homes** on community pages; admin: `SearchBaseUrl`, `SearchAccountKey`, `SearchSendReturnUrl` with a "Test link" anchor, and `Area.SearchQuery` (paste a query or URL, stored canonical). No search form, no redirect endpoint, no chips.

Acceptance:

- Every vector in the contract's section 7 passes against the builder (data-driven test); a non-https return URL is refused (vector 17).
- With `SearchBaseUrl` blank, no search CTA exists in any page's HTML.
- With it set, header and hero link to `{base}/` with `returnUrl` equal to the canonical URL of the current page; a community with a blank `SearchQuery` links to the search home, one with `city=Houma` links to `{base}/search?city=Houma&returnUrl=...`.
- An invalid pasted query is refused with a reason; a stored query is canonical.
- No public page contains a `<form>` whose action is a search URL or an `<input type="search">` (test).
- A fresh database created with the Production configuration has `SearchBaseUrl = https://search.beautifuldayrealty.com`; with the Development configuration it is blank (test of the seeder).
- End to end (needs the search service): brokerage page → search → **Back to** link returns. If the service is not available this one check is recorded as deferred and becomes part of launch gate G8.

**Amended by V1:** there is no "Search Homes" item in the header. The home hero primary button "Find Your Home" links to the search home when `SearchBaseUrl` is set and to `/buy` when it is blank (it is never hidden); the `/buy` hero and 404 page keep "Search Homes", hidden when blank. The page is never rendered with a server-side reachability probe. Before any deploy that contains S8, the owner confirms the search address answers or clears the setting in admin (gate G8); production is currently seeded with an address that does not answer.

## S9. Site notice (small)

**Detailed design: `S9_SITE_NOTICE_DESIGN.md` (2026-12-08). Build from it; where it and the text below disagree, it wins.** What it changes here: **no migration and no `SiteNotice` table** (five content blocks); an expiry is required (at most 60 days ahead, entered in Central time); the storm pointer to the hurricane guide sits under the home hero, not above it.

Scope: `SiteNotice` (+ migration), admin screen usable at phone width, `NoticeBar` above the header (plain text, optional link, tokens only); `Storm` tone adds a hurricane-guide callout at the top of home when that guide is published.

Acceptance:

- An active notice renders on every page as ordinary text (not `role="alert"`); an expired or blank one renders nothing, with no admin action needed at expiry.
- Storm tone with the hurricane guide unpublished shows the bar and no callout.
- Axe and contrast checks pass with the bar present.

## S10. SEO, hardening, performance, publish package

**Detailed design: `S10_SEO_HARDENING_DESIGN.md` (2026-12-08). Build from it; where it and the text below disagree, it wins.** What it changes here: no migration; **no custom `web.config`**; Lighthouse is an owner step on the live address, and the measurable budgets are tests; `scripts/release-check.ps1` (never uploads) joins the existing `scripts/publish-prod.ps1`; breadcrumb structured data comes from the `Breadcrumbs` component; HTML responses carry `no-transform`; `Security:HstsDays` setting; **`Site:LaunchApproved` stays false**, pinned by a guard test that only the launch commit may change.

Already delivered by D1 and only extended here: apex-to-`www` redirect, forwarded headers, HTTPS/HSTS, `robots.txt` and the indexing policy (`Site:LaunchApproved`).

Scope: canonical, Open Graph; `JsonLdBuilder` (brokerage node, `Person`, `BreadcrumbList`, `Article`); `sitemap.xml` (served, and named in `robots.txt`, only when the response is indexable under D1.5; otherwise 404); security headers and CSP; HSTS lifetime review; cache headers for static assets and fonts; `web.config`; `scripts/publish.ps1`; idempotent migration script; the launch checklist in `DEPLOYMENT_RUNBOOK.md` brought up to date (gates G1–G8, DNS records, Google Business Profile parity, the search side's return-host allowlist entry `beautifuldayrealty.com`). **This slice does not deploy.**

Acceptance:

- With seed settings and origin `https://www.beautifuldayrealty.com`, the brokerage JSON-LD equals `Fixtures/brokerage.schema.template.json` after substitution (semantic JSON comparison); `telephone` appears only when the phone is verified; the node has one stable `@id`; no rating markup exists.
- The sitemap contains exactly the live routes; a request to the apex host returns 301 to the same path on `www`.
- Headers on every response; the site runs under its own CSP with no console violations.
- Axe sweep over every public route with all content published in a test database: zero violations. Manual pass recorded: keyboard only, 200% text, 400% zoom, 320 px, a screen reader, reduced motion.
- Lighthouse mobile on home, a community, a guide and `/home-valuation`: Performance at least 95, Accessibility 100, LCP at most 2.0 s, CLS at most 0.05; budgets in `ARCHITECTURE.md` section 7 met (figures in the report).
- `scripts/release-check.ps1` publishes to `.local/publish` and checks the package; the folder runs with `dotnet BeautifulDay.Web.dll` on the development machine (IIS in-process hosting itself only where IIS or IIS Express is installed). Nothing is uploaded anywhere.

## S11. Newsletter (DEFERRED by the owner, 2026-12-08)

**Deferred. Not scheduled, not designed, not part of the remaining-slices release.** No newsletter form, table or setting is built by S5 to S10; `SiteSettings.NewsletterEnabled` stays false and unused, and the newsletter section of `/guides` is not rendered. The outline below is kept only as a record for when the owner asks for it.

Scope: subscriber table, the `/guides` form, double opt-in confirmation email with a signed link, signed unsubscribe link, export of confirmed addresses, privacy-page wording; `NewsletterEnabled` switch.

Acceptance:

- With the switch off there is no newsletter form anywhere and a direct post is rejected.
- An address is exportable only after confirmation; unsubscribe works without sign-in and is immediate; consent time and privacy version are stored.

## S12. Themes: Classic preserved, Signature added (2026-12-09)

**Detailed design: `S12_THEMES_DESIGN.md`. Build from it; where it and the general rules above disagree (new colors, a second stylesheet, new logo files for Signature only), it wins.** Visual reference and implementation contract: `docs/BDR-Signature/` (copied in step 0, read-only).

Summary: theme registry with ids `classic` (default, frozen: `site.css` and Classic markup unchanged, pinned by hash, golden HTML and a screenshot baseline) and `signature` ("Signature — Evergreen & Gold": its own layout, component overrides and a scoped stylesheet that Classic never loads). The chosen theme is the `site.theme` content block (**no migration**); unknown or missing falls back to Classic. Admin **Appearance** page: two cards, preview on the admin host for signed-in admins only (never cached or indexed), a one-line confirm step, one-click switch back to Classic. Supplied logos are used as sent. **Signature is never activated by a deploy.**

Follow-up **S12b** (quick links bar restyled in Signature and added to Classic, editable text, Signature headline wrap; the one owner-approved change to frozen Classic): `S12b_QUICK_LINKS_DESIGN.md`.

## V3 amendments (2026-12-08)

- **S5 Communities**: home section 6 is the ink band with three 4:3 tiles: published Houma and Thibodaux, plus a region tile "Bayou living" linking to `/communities`. Replaces the four-tile grid. A tile needs a photograph its source locates in that place (slots C1, C3, C0). "Explore" appears in the header with the first published community.
- **S7 Guides**: home section 7 is up to three text links with a top rule (`ul.tile-grid.link-rule-list`), no photographs; guide photographs G1 to G6 are not needed for the home page.
- **S8 Search**: `SearchLinks.Home` is replaced by the contract builder; the hero's first button keeps its label "Explore properties".
