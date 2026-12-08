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

`S0` scaffold and handoff assets → `S1` design system, shell and settings → `S2` core public pages → **`D1` deploy readiness** → `S3` admin → `S4` team → `S5` communities → `S6` lead capture → `S7` guides → `S8` search links → `S9` site notice → `S10` SEO, hardening and publish package. `S11` (newsletter) is optional and waits on the owner.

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

Already delivered by D1 and only extended here: apex-to-`www` redirect, forwarded headers, HTTPS/HSTS, `robots.txt` and the indexing policy (`Site:LaunchApproved`).

Scope: canonical, Open Graph; `JsonLdBuilder` (brokerage node, `Person`, `BreadcrumbList`, `Article`); `sitemap.xml` (served, and named in `robots.txt`, only when the response is indexable under D1.5; otherwise 404); security headers and CSP; HSTS lifetime review; cache headers for static assets and fonts; `web.config`; `scripts/publish.ps1`; idempotent migration script; the launch checklist in `DEPLOYMENT_RUNBOOK.md` brought up to date (gates G1–G8, DNS records, Google Business Profile parity, the search side's return-host allowlist entry `beautifuldayrealty.com`). **This slice does not deploy.**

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
