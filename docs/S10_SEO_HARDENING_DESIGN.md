# S10 design: SEO, hardening, performance, publish package

Written 2026-12-08 by the architect for a Sonnet implementer. Last of the remaining slices (after S6, S5, S7, S8, S9). Read `ARCHITECTURE.md` (sections 3, 6, 7), `BROKERAGE_SITE_DESIGN.md` (BD) sections 8 to 10, the handoff spec section 10, `DEPLOYMENT_RUNBOOK.md`, and the five earlier slice designs. **Where this file and BD or `BUILD_SLICES.md` disagree, this file wins.** American English throughout.

**`Site:LaunchApproved` stays `false`.** This slice builds and tests everything that happens at launch, and does not launch. It does not deploy either; the release itself is described in `REMAINING_SLICES_RELEASE_PLAN.md`.

## 1. What S10 delivers

- Head: canonical cleanup, Open Graph and card tags, theme color.
- Structured data: brokerage node, breadcrumbs on every inner page, `Article` on guides, the existing `Person`.
- `sitemap.xml` (only when the site is indexable) and the `Sitemap:` line in `robots.txt`.
- Security headers and a strict Content Security Policy; sign-in rate limit; HSTS lifetime setting.
- Budget and whole-site accessibility tests with everything published.
- `scripts/release-check.ps1` (build, test, schema script, publish to a local folder, verify the package).
- The launch switch: documented, tested, **not flipped**.
- `DEPLOYMENT_RUNBOOK.md` brought up to date.
- **No migration.**

## 2. Decisions

| # | Decision | Why |
| --- | --- | --- |
| H-1 | CSP: `default-src 'self'; script-src 'none'; style-src 'self'; img-src 'self' data:; font-src 'self'; connect-src 'self'; form-action 'self'; base-uri 'self'; frame-ancestors 'none'; object-src 'none'`. The same policy on admin | The site ships no script. JSON-LD blocks are data, not executed script, and are not subject to `script-src`; verified by a browser test (section 9), with a stop-and-report if any browser reports a violation |
| H-2 | Every HTML response carries `Cache-Control: … no-transform` | Cloudflare's Email Address Obfuscation (on by default for a zone) rewrites email addresses to need a Cloudflare script, which the CSP blocks: visitors and admins would see "[email protected]". `no-transform` tells Cloudflare not to rewrite the page. The owner should also switch the feature off (release notes) |
| H-3 | **No custom `web.config` is added.** The SDK-generated one is published as today | A locked configuration section on shared hosting turns a header tweak into a site-wide 500.19. Not worth the risk for removing `X-Powered-By`. Recorded as an optional follow-up to try by hand with a rollback ready |
| H-4 | Lighthouse is not run by the build (no Node, no npm in this repository). The budgets that can be measured deterministically are tests (section 9); a Lighthouse / PageSpeed run on the live address is an owner step on the launch checklist | ARCHITECTURE section 2: no npm |
| H-5 | Open Graph image: the home hero photograph's 1200 px derivative when the home page has one, otherwise the logo file. Both are WebP | No new asset pipeline; the logo is never re-encoded. Some link previewers handle WebP poorly: a 1200 × 630 JPEG supplied by the owner is an optional follow-up (slot O1) |
| H-6 | Breadcrumb structured data is emitted by the `Breadcrumbs` component itself from the crumbs it shows | One source for visible and structured breadcrumbs; every inner page gets it with no page edits |
| H-7 | The sitemap and the `Sitemap:` line exist only when the response is indexable (Production, `LaunchApproved`, canonical host); otherwise `/sitemap.xml` is 404 | D1.5 |
| H-8 | HSTS lifetime becomes a setting, `Security:HstsDays`, default 30 (today's value). Launch raises it to 365 in `appsettings.Production.json`. No `includeSubDomains` (the search service lives on a sibling subdomain run by another application), no preload | Review asked for by `BUILD_SLICES.md` |
| H-9 | The launch switch stays the committed setting `Site:LaunchApproved`, pinned `false` by a guard test that the launch commit must change in the same commit | Two deliberate edits, one auditable commit; an accidental flip fails the build |
| H-10 | Sign-in posts are rate limited: 10 per client address per 5 minutes (in addition to Identity lockout) | Hardening; reuses S6's limiter |

## 3. Head and metadata

### 3.1 `PageHead.razor`

Add parameters `OgType` (default `website`), `OgImage` (`MediaImage?` or a path), and emit, when a canonical origin is configured and the page is not `NoIndex`:

```html
<link rel="canonical" href="https://www.beautifuldayrealty.com/buy" />
<meta property="og:site_name" content="Beautiful Day Realty" />
<meta property="og:type" content="website" />
<meta property="og:title" content="{title}" />
<meta property="og:description" content="{description}" />        <!-- only when there is one -->
<meta property="og:url" content="{canonical}" />
<meta property="og:image" content="{absolute image URL}" />
<meta property="og:image:width" content="…" /> <meta property="og:image:height" content="…" />
<meta property="og:image:alt" content="{alt}" />                   <!-- only for a photograph with alt text -->
<meta name="twitter:card" content="summary_large_image" />
```

- **Canonical path:** lower-cased, query and fragment removed, trailing slash removed except for `/` (routes match case-insensitively, so `/Buy` must canonicalize to `/buy`). Move the logic to `Seo/PageMeta.cs` (`CanonicalUrl(origin, path)`), unit-tested, and reuse it in the sitemap, JSON-LD and `SearchLinkBuilder.ReturnUrlFor`.
- **Image:** the page's own `OgImage` if given; else the home page's hero `Media` at `MediaWidths` nearest 1200 (`origin + MediaImage.Url(...)`) when it exists and its `Source` is not `Unknown`; else `origin + "/images/BeautifulDayRealty_logo.webp"` (2000 × 990, alt "Beautiful Day Realty, LLC").
- `OgType`: `profile` on agent profiles (image = the card portrait), `article` on guides, `website` elsewhere.
- `NoIndex` pages (thank-you, not-found, error, the friendly 400) emit no canonical and no Open Graph tags.
- `App.razor`: add `<meta name="theme-color" content="#000000" />`. This is the one place a color literal appears outside `site.css`; add it to the guard test's allow-list by exact match.

### 3.2 Titles and descriptions

No copy changes. Test: every live route has a non-empty, unique `<title>` and a non-empty meta description, and no description names a hidden agent, community or guide topic (rules already in S4, S5, S7).

## 4. Structured data (`Seo/JsonLdBuilder.cs`)

All nodes are built as `JsonObject`s and serialized with the default encoder (existing rule). New `Components/Shared/JsonLd.razor`: `[Parameter] string? Json`; renders `<script type="application/ld+json">…</script>` through `MarkupString` when not null (the one sanctioned use; move the existing inline use in `AgentProfile.razor` to it). The guard test that forbids `<script src` is unaffected; extend it to assert that the only `<script` in `Components/` is inside `JsonLd.razor`.

| Node | Builder | Where | Content |
| --- | --- | --- | --- |
| Brokerage | `Brokerage(origin, settings)` | `/` and `/contact` | Exactly `brokerage.schema.template.json`: `@context`, `@type` `RealEstateAgent`, `@id` `{origin}/#brokerage`, `name` (`LegalName`), `url`, `logo`, `address` (`PostalAddress` from the settings; omitted entirely if street, city, state or postal is blank), `areaServed` (one `AdministrativeArea` per non-blank line of `AreasServedText`; omitted when none). Plus, only when filled: `telephone` (only when `PhoneVerified`), `email`, `sameAs` (array of the filled Facebook, Instagram and Google Business Profile addresses). Property order as in the template, then the optional ones |
| Breadcrumbs | `Breadcrumbs(origin, crumbs)` | Emitted by `Breadcrumbs.razor` on every page that shows breadcrumbs | `BreadcrumbList`; position 1 is "Home" → `{origin}/`; each crumb with an href → `origin + href`; the last crumb's `item` is the page's canonical URL |
| Person | `AgentProfile(...)` (exists) | Agent profiles | Unchanged, except that its own `BreadcrumbList` is removed (H-6) so the page has one |
| Article | `GuideArticle(origin, settings, guide)` | Public guide pages | `@type` `Article`, `@id` `{url}#article`, `headline` (title), `description` (summary, when filled), `mainEntityOfPage` (url), `dateModified` (`ReviewedOn` as `yyyy-MM-dd`), `author` and `publisher`: `{ "@type": "Organization", "@id": "{origin}/#brokerage", "name": LegalName }`. No `datePublished` (unknown; not invented), no image unless the guide has a hero photograph |

Never emitted: ratings, reviews, `FAQPage`, prices, awards, credentials, opening hours (the hours setting is free text), geo coordinates, any agent email. A blank value omits its property; no empty string or placeholder is ever serialized (test walks every emitted JSON document for `""`, `null` and `REPLACE`).

`null` origin (not configured) emits nothing anywhere.

## 5. Sitemap and robots (`Common/SiteEndpoints.cs`)

`MapSitemap()`: `GET /sitemap.xml`.

- Not indexable (per `IndexingPolicy`): `Results.NotFound()`.
- Otherwise `application/xml; charset=utf-8`, `Cache-Control: public, max-age=3600`, a `urlset` in the sitemaps.org namespace with one `<url>` per live route, `<loc>` = canonical URL, `<lastmod>` = `yyyy-MM-dd` (UTC):

| Routes | Live when | `lastmod` |
| --- | --- | --- |
| `/` and each key in `LiveRoutes.Implemented` | `IsLiveAsync(key)` | The page row's `UpdatedUtc`; for `/`, `/our-team`, `/communities`, `/guides` the latest `UpdatedUtc` among the page row and the rows it lists |
| `/our-team/{slug}` | Each public agent | Agent `UpdatedUtc` |
| `/communities/{slug}` | Each public community | Its page row `UpdatedUtc` |
| `/guides/{slug}` | Each public guide | Its `ReviewedOn` (falls back to the page row) |

Never listed: `/thanks/*`, `/not-found`, `/Error`, `/admin`, `/account`, `/internal`, `/media`, `/healthz`. Build the XML with `XDocument` (escaping), not string concatenation. Put the route enumeration in `Seo/SiteMap.cs` (`Task<IReadOnlyList<SitemapEntry>> BuildAsync(...)`) so the tests and the accessibility sweep can use the same list.

`MapRobots`: when indexable, append `Sitemap: {origin}/sitemap.xml`. The not-indexable body is unchanged (`Disallow: /`).

`AdminHostExact` is unchanged: `/sitemap.xml` on the admin host is 404 by the existing gate.

## 6. Security and hardening

### 6.1 `UseSecurityHeaders()` (new middleware in `SiteEndpoints.cs`, first in the pipeline after forwarded headers)

`Response.OnStarting` sets, on every response (pages, redirects, errors, static files, endpoints):

| Header | Value |
| --- | --- |
| `Content-Security-Policy` | H-1 |
| `X-Content-Type-Options` | `nosniff` |
| `Referrer-Policy` | `strict-origin-when-cross-origin` |
| `X-Frame-Options` | `DENY` |
| `Permissions-Policy` | `camera=(), geolocation=(), microphone=(), payment=(), usb=()` |
| `Cross-Origin-Opener-Policy` | `same-origin` |

And, when the response `Content-Type` starts with `text/html`: if `Cache-Control` is absent set `no-cache, no-transform`; if present and it does not contain `no-transform`, append `, no-transform` (H-2). Static assets keep their own caching (fingerprinted assets from `MapStaticAssets` stay immutable; `/media` keeps its long lifetime).

If `SiteSettings.AnalyticsSnippetEnabled` is ever implemented it must extend the CSP deliberately; today the flag has no effect and no snippet exists. Do not add one.

### 6.2 HSTS

`AddHsts`: `MaxAge = TimeSpan.FromDays(config.GetValue("Security:HstsDays", 30))`; `IncludeSubDomains = false`; `Preload = false`. Startup check: a value outside 1 to 730 fails with a clear message. No value is added to the settings files in this slice.

### 6.3 Sign-in rate limit

Extend S6's global limiter: a POST to `/account/login` gets a fixed window of 10 per 5 minutes per client address (own partition key prefix `login:`), same 429 response. Admin page posts are not limited.

### 6.4 Error handling review (verify, fix only if wrong)

- `/Error` answers 500 with the generic copy, no exception text, no stack, `noindex`.
- Unknown URLs answer 404 with the branded page; the friendly 400 from S6 still works under the CSP.
- `AllowedHosts` in `appsettings.Production.json` is unchanged.
- No response on the public host discloses the framework version in the body. (The `Server` / `X-Powered-By` headers come from IIS: H-3.)
- `/internal/*` answers 404 without the token.
- A grep-style guard test: no `Console.Write`, no `LogInformation`/`LogWarning`/`LogError` call in `Common/Email`, `LeadForm.razor` or the lead admin pages passes a lead property (`.Name`, `.Email`, `.Phone`, `.Message`) as an argument.

## 7. Performance

No functional change is expected; this section is measurement plus fixes for anything that fails.

| Budget (ARCHITECTURE section 7) | How it is checked |
| --- | --- |
| CSS at most 35 KB compressed, one file | Test: gzip `wwwroot/css/site.css` in memory, assert ≤ 35 × 1024; assert public pages link exactly one stylesheet |
| JavaScript 0 | Existing guard (no `<script src`); browser test: zero requests of resource type `script` on every public route |
| Fonts at most 160 KB in three files | Existing guard |
| Hero image at most 140 KB at mobile width | Browser test at 390 × 844, device scale factor 2: the home hero's chosen image response is ≤ 140 × 1024 bytes. If it fails, lower the WebP quality for the largest derivatives or fix `HeroSizesFor`; do not change the photograph |
| No third-party requests | Existing test, extended to every route in the sitemap list |
| CLS at most 0.05 | Browser test on `/`, a community, a guide and `/home-valuation` at 390 and 1280: sum of `layout-shift` entries (buffered `PerformanceObserver`, `hadRecentInput` false) after `document.fonts.ready` and a scroll to the bottom ≤ 0.05. Every `img` already has `width`/`height` |
| LCP at most 2.0 s; Lighthouse Performance ≥ 95, Accessibility 100 | Not measurable meaningfully on a test server. Owner step on the live address (release plan). The test only asserts the LCP candidate is right: home hero `img` is `loading="eager"`, `fetchpriority="high"`, and the two upright fonts are preloaded |

Cache headers to verify (test against the Production factory): `/css/site.{hash}.css` and fonts referenced through `@Assets` are `immutable` with a long `max-age`; `/media/*` long-lived; HTML `no-cache` or `no-store`, always with `no-transform`.

## 8. Publish package and launch switch

### 8.1 `scripts/release-check.ps1` (new)

Runs from anywhere; changes nothing outside `.local/`; **uploads nothing**.

1. `dotnet build -c Release` (zero warnings) and `dotnet test` for `tests/BeautifulDay.Tests`. `-SkipA11y` switch omits the browser project; by default it runs too.
2. `scripts/make-schema.ps1` → `.local/schema.sql`; print its size and the list of migrations it contains; fail if it contains `DROP TABLE`, `DROP COLUMN` or `ALTER COLUMN`.
3. `dotnet publish src/BeautifulDay.Web -c Release -o .local/publish` (folder publish; not the Web Deploy profile).
4. Verify the folder: `BeautifulDay.Web.dll`, `web.config` (SDK-generated, `hostingModel="inprocess"`), `appsettings.Production.json` present; **no** `appsettings.Local.json`, **no** `App_Data`, no `.pdb` requirement either way; `Data/Seed/photos/*.jpg` present for every entry in `photos.json`; `wwwroot/fonts` has the three WOFF2 files and two license texts; `appsettings.Production.json` parses and has `Site.LaunchApproved == false`, `Search.DefaultBaseUrl == ""`, no key named `Password`, no `ConnectionStrings`.
5. Print a summary: commit hash, pending-migration names relative to the previous release (from the schema script), and the reminder lines from `REMAINING_SLICES_RELEASE_PLAN.md` section 3.

`scripts/publish-prod.ps1` is unchanged (it deploys; this script never calls it). `ARCHITECTURE.md` section 1 names `publish.ps1`; correct it to the two real script names.

Local run of the package (replaces the `BUILD_SLICES.md` line about IIS on the development machine): start `.local/publish` with `dotnet BeautifulDay.Web.dll` under `ASPNETCORE_ENVIRONMENT=Development` (LocalDB) and request `/healthz` and `/`. IIS in-process hosting itself can only be exercised where IIS or IIS Express is installed; say in the report whether it was. This check is manual and does not block: the same build shape is already running on the host.

### 8.2 Launch switch (designed, not flipped)

- State: `Site:LaunchApproved` in `appsettings.Production.json` (`false`). `IndexingPolicy` already reads it per request.
- Guard test `Production_configuration_is_not_launched` asserts the committed value is `false`, with this comment: "Launch commit: change this expectation and appsettings.Production.json together, with the owner's approval named in the commit message. Nothing else may change this value."
- Admin dashboard: at the top of "Launch gates", one plain sentence from `IndexingPolicy`: "Search engines are blocked: the site is not launched." or "The site is launched: search engines may index www." (G7 already shows the same fact as a gate; this is the headline.)
- **Launch procedure** (runbook section 5, rewritten; performed later, by the owner's instruction only):
  1. Every gate on the dashboard is met; guides and communities that should be public are published; the privacy policy is approved.
  2. One commit: `LaunchApproved: true`, `Security:HstsDays: 365`, the guard test expectation, message "Launch: approved by {owner} on {date}".
  3. `scripts/release-check.ps1`, then `scripts/publish-prod.ps1`.
  4. Verify on `www`: no `X-Robots-Tag`, no robots meta on home, `robots.txt` lists the four disallows and the `Sitemap:` line, `/sitemap.xml` lists the live routes; on `admin.` and `*.siteasp.net`: still `noindex`, `Disallow: /`, sitemap 404.
  5. Submit the sitemap in Google Search Console and Bing Webmaster Tools; run PageSpeed Insights on home, a community, a guide and `/home-valuation`.
- **Emergency close** without a redeploy: add `"Site": { "LaunchApproved": false }` to the server's `appsettings.Local.json` (it is loaded last, wins, and reloads on change). Remove the entry to reopen. That file should never hold `true`: the launch commit is the record of approval. `/internal/diag` prints the effective `launch approved` and `indexable` values, and the smoke test reads them after every deploy.

## 9. Tests to add

`tests/BeautifulDay.Tests`:

1. `PageMetaTests`: canonical for `/`, `/Buy`, `/buy/`, `/contact?agent=x#f`, blank origin.
2. `JsonLdTests`: brokerage node from seed settings equals `Fixtures/brokerage.schema.template.json` after substituting the origin (semantic JSON comparison); `telephone` only when verified; `email` and `sameAs` only when filled; address omitted when incomplete; one stable `@id`; breadcrumbs positions and URLs; article fields; no document contains `""`, `null`, `aggregateRating`, `review` or `FAQPage`.
3. I head: on `/`, `/buy`, an agent profile, a community and a guide: one canonical, lower-case; Open Graph tags present with absolute `https` URLs; `og:type` per page; thank-you and not-found pages have neither canonical nor Open Graph tags.
4. I structured data: `/` and `/contact` carry the brokerage node; every breadcrumb page carries exactly one `BreadcrumbList` whose names equal the visible crumbs; a profile has one `Person` and one `BreadcrumbList`; a guide has one `Article`.
5. I sitemap (Production factory with `LaunchApproved` true through test configuration only): lists exactly the routes of `SiteMap.BuildAsync`, which equal the set reached by crawling internal links from `/` (minus `/thanks`); hidden agents, West End and draft guides are absent; every `<loc>` is canonical; `robots.txt` has the `Sitemap:` line. With `LaunchApproved` false: `/sitemap.xml` is 404 and `robots.txt` is `Disallow: /`. On the admin host: 404.
6. I headers (Production factory): each header of 6.1 on `/`, on a 404, on a 301 from the apex host, on `/css/…`, on `/healthz`, on `/admin` (sign-in redirect); HTML responses contain `no-transform`; HSTS `max-age` follows `Security:HstsDays`.
7. I sign-in limiter: the 11th POST to `/account/login` inside the window answers 429.
8. Budget: gzipped `site.css` ≤ 35 KB.
9. `GuardTests`: `Production_configuration_is_not_launched`; `appsettings.Production.json` has a blank `Search:DefaultBaseUrl` and no secret-shaped key; the only `<script` under `Components/` is in `JsonLd.razor`; `theme-color` literal allow-listed; no `web.config` file is tracked under `src/`.
10. Unique titles and non-empty descriptions over every sitemap route.

`tests/BeautifulDay.A11y` (new fixture `FullSiteFactory`: all three agents public with synthetic portraits, all four communities published, all six guides published with reviewed dates and source addresses, a storm notice active, search address set to `https://search.example.com`):

11. Axe, zero violations, at 1280 and 375, over **every route in `SiteMap.BuildAsync`** plus `/thanks/contact`, the not-found page, and each form's error state.
12. One `h1` and ordered headings over the same list.
13. CSP: load every route with a console listener; assert no message containing "Content Security Policy" and no failed request; assert the JSON-LD `script` elements are present in the DOM.
14. Zero `script` requests and zero other-origin requests over the same list.
15. CLS and hero-bytes budgets (section 7).
16. Keyboard pass on `/`, `/contact` and a guide: every focusable element is reached, focus is visible (computed outline 3 px), no trap; mobile menu opens with Enter and its links are reachable.

Manual checks the agents cannot fully perform (screen reader, 400 % zoom judgment, real-device reduced motion, Lighthouse on the live address) are listed in the slice report as **not done** and left on the launch checklist. Do not describe the site as WCAG-conformant; report what was measured.

## 10. Implementation order

1. `PageMeta`, canonical cleanup, Open Graph tags, theme color. Tests 1, 3.
2. `JsonLd.razor`, `JsonLdBuilder` (brokerage, breadcrumbs, article), `Breadcrumbs.razor`, page wiring. Tests 2, 4.
3. `SiteMap`, `/sitemap.xml`, robots line. Tests 5, 10.
4. Security headers, `no-transform`, HSTS setting, sign-in limiter, error-handling review. Tests 6, 7, and browser test 13 (fix any violation at its source; never loosen the policy without stopping to ask).
5. Budgets and `FullSiteFactory` sweeps. Tests 8, 11, 12, 14, 15, 16. Fix what they find.
6. Launch-switch guard and dashboard sentence. Test 9.
7. `scripts/release-check.ps1`; run it.
8. Docs: `DEPLOYMENT_RUNBOOK.md` (section 2.3 "The S5–S10 release" from the release plan; section 3 smoke tests for forms, headers, CSP, `no-transform`, sitemap 404 while unlaunched; section 5 launch procedure and emergency close; Cloudflare notes), `ARCHITECTURE.md` (script names, configuration keys `Email:*`, `Security:HstsDays`, `LeadCapture:*`), BD section 8. Slice report with every measured figure.

## 11. Release notes for the owner

- **Database:** no change. Nothing to import for this slice.
- **The site is still closed to search engines.** Nothing in this release changes that. Launching is a separate, single commit made only on your instruction (runbook section 5); the build fails if that setting changes by accident.
- **Cloudflare, please check once:** Scrape Shield → **Email Address Obfuscation: off**; Speed → **Rocket Loader: off**; no automatic Web Analytics (RUM) injection. The site now forbids all scripts for security, so these features cannot work and would only cause errors. The site also asks Cloudflare not to rewrite its pages, but switching the features off is the clean fix.
- **Link previews** (when someone shares a page) use the home page photograph, or the logo if there is none. If previews look wrong on a particular platform, supply a 1200 × 630 JPEG and we will wire it in.
- **Speed and accessibility scores:** the measurable budgets are tested automatically. A Lighthouse / PageSpeed Insights run on the live address, a screen-reader pass and a 400 % zoom check remain on the launch checklist for a person to do.
- **Not done on purpose:** no custom IIS `web.config` (risk of taking the site down on shared hosting); the `Server` header is therefore still sent by IIS.
- `scripts\release-check.ps1` builds, tests, writes `.local\schema.sql` and a local publish folder and checks them. It never uploads. `scripts\publish-prod.ps1` remains the only thing that deploys.
