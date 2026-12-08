# Design decisions: reconciling the two designs

Date: 2026-12-08. Two designs existed for this site:

- **The handoff** (`docs/beautiful-day-handoff/`, written by ChatGPT, approved by the owner): creative direction "Timeless Elegance", copy, sitemap, tokens, tagline, agents.
- **The architect docs** (`ARCHITECTURE.md`, `BROKERAGE_SITE_DESIGN.md`, `BRAND_AND_UX_DESIGN.md`, `BUILD_SLICES.md`).

## Authority order (from now on)

1. The owner's stated requirements (listed in `ARCHITECTURE.md`, "Fixed requirements").
2. `docs/beautiful-day-handoff/DESIGN_SPEC.md` and its assets: brand, voice, tagline, tokens, fonts, sitemap and URLs, page sections and copy, component behaviour, form fields and success copy, SEO titles and descriptions, imagery direction, agents.
3. `ARCHITECTURE.md` and `BROKERAGE_SITE_DESIGN.md` (BD): engineering. Data model, admin, review gates, hide-when-blank, lead pipeline, search link building, security, hosting, testing.
4. `BRAND_AND_UX_DESIGN.md` (BX): superseded except the parts its banner lists as still in force.

The handoff folder is a read-only record. Nobody edits it. Working copies of its assets live in the project (see `BUILD_SLICES.md`, S0).

## Conflicts where the handoff wins

| # | Topic | Architect docs said | Handoff says | Resolution |
| --- | --- | --- | --- | --- |
| 1 | Creative concept | "Clear skies, straight answers": onyx, silver, daylight ivory, haint blue, one gold accent; day-star, key-rule, arch-image and key sign-off motifs; illustrated fallback hero and parish map | "Timeless Elegance": black header and footer, ivory content, taupe alternate sections, silver decoration on dark only; no green or gold | Handoff. All BX motifs, the haint and gold colours and the illustrations are dropped |
| 2 | Tokens | BX 2.2 / 2.7 token set | `beautiful-day.css` `:root` block | Handoff, value for value. A test keeps the project stylesheet's tokens identical to the handoff file |
| 3 | Fonts | Cormorant Garamond + Hanken Grotesk | Cormorant Garamond + DM Sans | Handoff. Hanken Grotesk is dropped |
| 4 | Tagline | BX 1.5 options ("The key to your beautiful day") | "Every beautiful day begins with home." | Handoff |
| 5 | Logo handling | Derive transparent PNGs by luminance-to-alpha, a one-tone on-light version, the key cropped alone, a hand-traced SVG key, three admin logo slots, SVG upload | Use the supplied black-and-silver logo unchanged, on black | Handoff, and stricter: the site serves a **byte-identical** copy of the supplied WebP on black bands only. No recolour, no trace, no light version, no logo upload slots, no SVG sanitiser. One open item: the favicon (see "Open items") |
| 6 | URLs | `/about`, `/agents`, `/areas`, `/resources`, `/relocation`, `/vacation-rentals`, `/sell/home-value`, `/reviews`, `/terms`, parish pages, `/resources/market-notes` | `/our-team`, `/communities`, `/guides`, `/relocate`, `/rentals`, `/home-valuation`, `/showing`, `/relocation-guide`; no about, reviews, terms, parish or market-notes pages | Handoff sitemap exactly. Nothing is live yet, so no redirects from the old paths are needed |
| 7 | Navigation | Buy, Sell, Relocate, Rentals, Communities, Guides, About; two-row sticky header; mobile action bar | Buy, Sell, Relocate, Communities, Our Team, Guides; Rentals in the nav; prominent Search Homes and Contact; `<details>` mobile menu | Handoff. Single black header, not sticky. The mobile action bar is dropped |
| 8 | Agents | Karly and Angela seeded **published** with phone numbers from flyers; Karly's number also seeded as the brokerage phone | Three agents (Karly, Angela, Sarah), all `approved: false`, phones are unverified candidates | Handoff and the owner's requirement. All three are seeded hidden; no phone is rendered until it is marked verified; the brokerage phone is seeded blank |
| 9 | Statistics | `Stat` rows and a stats band, hidden until published | No statistics fields or sections, even if supplied later | Handoff. The `Stat` entity and band are removed from the design |
| 10 | Listing-search touchpoints | Quick-search form, `/go/search` redirect, shortcut chips, "our listings" link, hand-entered featured listings | A plain external link; no local search UI; deep links only after verification | Handoff. Quick search, `/go/search`, `SearchShortcut` and `FeaturedListing` are removed. What remains: "Search Homes" to the search home, and a per-community link that deep-links only when an admin has entered a verified query |
| 11 | Home valuation form | Two-step form at `/sell/home-value` | One form at `/home-valuation` with the handoff's fields | Handoff |
| 12 | Relocation offer | Ungated on-page guide plus a "packet" request at `/relocation#packet`, drive-time table | `/relocate` page plus a request form at `/relocation-guide`; no promise of a download until one exists | Handoff. `DriveTime` is removed |
| 13 | Rentals | Two doors (stay / own), each with its own form | One page; inquiries go to `/contact?interest=rentals` | Handoff |
| 14 | Newsletter | Collect addresses for export; no confirmation step | Double opt-in and an unsubscribe mechanism are required; hidden until operational | Handoff. The form stays hidden and unbuilt until slice S11, which must implement confirmation and unsubscribe before it can be switched on |
| 15 | Guides | Seven guides under `/resources` | Six guides under `/guides` with fixed slugs; bodies are briefs to expand and verify | Handoff. Six rows seeded unpublished |
| 16 | Communities | Sectioned community and parish pages, illustrated map | Four community pages, three sections each | Handoff. `Area.Kind`, the section fields and the map are removed |
| 17 | SEO titles | `{Page} \| Beautiful Day Realty, Houma, LA` | Per-page titles and descriptions in handoff section 10 | Handoff, seeded as editable data |
| 18 | JSON-LD | Large node set (WebSite, Service, Article, Place...) | Brokerage node per the template, `Person` on approved profiles, `BreadcrumbList` | Handoff set, plus `Article` on published guides (kept; harmless and useful). The template file is the golden fixture for the builder's test |
| 19 | Voice | "Neighbour on the porch", a little dry | Warm, clear, practical, optimistic, never pushy; first person only for agent-approved statements | Handoff |
| 20 | Brand colours editable in admin | `BrandBackground` / `BrandText` / `BrandPrimary` with contrast feedback | Fixed tokens | Handoff. `BrandColor` / `BrandPalette` are removed |

## Kept from the architect docs (handoff silent or compatible)

| Topic | Decision |
| --- | --- |
| Admin-editable content | Kept. Copy from the handoff is **seed data** in the database, edited in `/admin`. The handoff asks for "data-driven" agents and review gates; a database is how those are honoured |
| Hide-when-blank | Kept and extended: a blank fact renders nothing; a section, nav item or CTA whose target has nothing published renders nothing (BD section 3.2) |
| Review gates | Kept: agents unapproved, communities and guides unpublished, privacy text unapproved, until a person signs each off in admin |
| Lead handling | Kept: save first, outbox, retry, honeypot + minimum fill time + rate limit, Post/Redirect/Get to `/thanks/{kind}`, consent text stored. Field lists and success copy now come from the handoff |
| `SearchContract` | Kept, reduced to what the handoff allows: search home link, community link, `returnUrl`, optional `account`. All 17 contract vectors still tested |
| Site notice / storm mode | **Kept, simplified.** A plain text bar above the header with an expiry; in `Storm` tone the home page promotes the hurricane guide when that guide is published. It uses existing tokens and adds no decoration, so it does not disturb the direction. The greeting "day line" is **dropped** (not part of the approved direction) |
| Hosting, security headers, CSP, admin host restriction, health check | Kept |
| Performance budgets | Kept; the font budget is revised (see below) and the JavaScript budget becomes zero |
| Fair-housing rules for copy | Kept (they agree with the handoff's "avoid steering" rule) |
| `/thanks/{kind}` pages | Kept as the engineering form of the handoff's "accessible confirmation with next steps", `noindex` |

## Changes that follow from the owner's requirements

| Topic | Decision |
| --- | --- |
| Rendering | **The whole application is static SSR, admin included.** No interactive render mode, no SignalR circuit, no `blazor.web.js`. The earlier plan had `/admin` on InteractiveServer; it is not needed for forms-based editing and contradicts "Blazor static SSR" |
| JavaScript | None is shipped in v1. The mobile menu is `<details>`; forms are plain POSTs. Adding any script needs an architect decision |
| Dependencies | Runtime packages are limited to EF Core SQL Server, ASP.NET Core Identity, MailKit and SkiaSharp (photo derivatives). Test-only: xUnit, `Microsoft.AspNetCore.Mvc.Testing`, AngleSharp, and (separate accessibility project) Playwright with axe |
| Canonical host | **`https://www.beautifuldayrealty.com`**. The apex `beautifuldayrealty.com` redirects to it with 301. Reasons: the site, `search.` and `admin.` sit as sibling subdomains; `www` attaches to the host by an ordinary CNAME; print can still say "beautifuldayrealty.com" |
| Deployment | No slice deploys. Putting a build online is a runbook step the owner approves each time. Since 2026-12-08 the site may be deployed early, unlaunched (see "Early deploy" below); slice D1 makes that safe and S10 completes the hardening |

## Early deploy (2026-12-08)

The owner wants the site on the production host (monsterasp IIS behind Cloudflare, proxied, Full (strict)) before the remaining slices and before launch approval. Slice D1 implements these decisions.

| Topic | Decision | Why |
| --- | --- | --- |
| Production content | The seeder runs at startup in every environment, insert-missing-only, with a `SeedSet` marker for rows an editor may delete. Schema still comes only from the imported script | Rejected: seed SQL appended to the schema script (a second copy of `content.json` that drifts, with the same guards rewritten in T-SQL); a one-time admin or command-line action (no admin exists before S3 and the host offers no shell). The seeder already had the right semantics and tests; its one flaw (FAQs returning after an editor deletes them all) is fixed by the marker |
| Apex redirect | In the application, driven by `Site:RedirectHosts`; 301, path and query kept. The hosting panel's "redirect all domains to one" stays off | The panel option would also redirect `admin.` and the `siteasp.net` test address. One implementation, tested, independent of the DNS provider |
| Proxy trust | Trust Cloudflare's published ranges (configuration, not code) for `X-Forwarded-Proto` and `CF-Connecting-IP` only | The origin address is reachable directly, so trusting every sender would let anyone forge a client address and defeat the lead-form rate limit. Under Full (strict) IIS already sees HTTPS; the forwarded scheme is what turns a visitor's plain-HTTP request into a redirect. Same shape as the Storefront project (explicit known proxies, nothing trusted by default), with networks added because Cloudflare is a set of ranges, not one address |
| Data protection | Persisted to `DataProtection:KeyPath` now, default `App_Data/keys`; media default `App_Data/media` | Antiforgery already depends on it, and the first deploy is the cheapest moment to learn whether the folder is writable. Storefront runs with `App_Data/keys` on the same host |
| Startup checks | Fail fast outside Development, all failures in one message, no secrets in it | A half-configured production site that renders empty pages or silently loses keys is worse than one that refuses to start |
| Admin host before S3 | Plain 404 for everything but health, robots and static assets | Serving the public site there would be duplicate content on a second host; a placeholder page would be copy nobody approved |
| Indexing | Closed until `Site:LaunchApproved` is true: `noindex` header and meta everywhere plus `robots.txt` `Disallow: /` | The launch gates are open (no verified phone, draft privacy text). The flag is configuration, changed by a recorded commit and redeploy, which is the record gate G7 asks for |

## Corrections to the handoff (not creative; recorded so nobody is surprised)

| Item | Correction |
| --- | --- |
| Handoff README says to copy the folder into `RealEstateMLS` and "integrate into the existing static SSR project" | The brokerage site is its own repository (`BeautifulDayRealty`) and nothing is built yet. The folder lives at `BeautifulDayRealty/docs/beautiful-day-handoff/` |
| `.site-header` and `.site-footer` do not inherit the dark-surface button and focus rules | Header and footer elements also carry the `surface-dark` class |
| `.skip-link` has no visible style when focused | S1 gives it a background, padding and the standard focus ring using existing tokens |
| `--border` (#807970) is 4.30:1 on white | Acceptable as a field boundary (3:1 needed); never used as text colour |
| CSS assumes variable font files | Confirmed as the plan (S0); a static-weight fallback is specified if the variable files cannot be obtained |
| "AVIF/WebP" images | WebP only. The image library does not encode AVIF and one more dependency is not justified |
| West End hero copy contains an instruction to the brokerage ("confirm its boundaries...") | Seeded as "Explore the West End area with local guidance."; the page stays unpublished until Karly confirms what "West End" means |
| Angela's "Local perspective" copy ("Ask Angela about the communities she serves") | The service-areas section is omitted when an agent has no areas, per the handoff's own "omit if unconfirmed" |
| Privacy page copy is a drafting note | Only its first sentence is seeded; an approved policy is a launch gate |

## Open items (none blocks S0)

1. **Favicon.** The handoff is silent. Proposed: the key cropped, pixels unaltered, from the supplied logo onto a black square. This is a crop of the logo, so Karly approves it before launch; until then the favicon is a plain black square (S1).
2. **Logo background.** The header is `#000000`; the WebP looks pure black but is lossy. S1 checks a screenshot for a visible box edge. If one shows, the implementer stops and asks; the logo file is not altered.
3. **Launch gates** that need Karly: verified brokerage phone, licence and disclosure line, approved privacy policy, lead-notification address and mail settings, approval of each agent profile (portrait, bio, role, phone), review of community and guide copy, the meaning of "West End", rental service scope, photography.
4. **Search service address.** Decided by the owner (2026-12-08): `https://search.beautifuldayrealty.com` for now (Karly's tenant host; no separate platform domain yet). It is the production default of the admin setting `SearchBaseUrl` and stays editable; development defaults to blank. Before launch the address must answer, or the setting is cleared (launch gate G8).
