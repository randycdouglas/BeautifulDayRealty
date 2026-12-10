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

## Visual fidelity (2026-12-08): second handoff and the owner's homepage corrections

A second, mandatory handoff arrived at `docs/beautiful-day-visual-handoff/` (README, two reference pages, a reference stylesheet). It was followed the same day by the owner's written homepage corrections and two decisions on photography. Slice V1 in `BUILD_SLICES.md` implements this section.

**Authority for appearance and layout**, highest first: (1) the owner's corrections of 2026-12-08, recorded below; (2) the visual handoff; (3) `DESIGN_SPEC.md`. Everything that is not appearance (routes, forms, review gates, hide-when-blank, SEO, engineering) keeps the authority order at the top of this document. The visual handoff folder is read-only, like the first.

What was checked: both reference pages rendered at 1440, 1024, 768 and 390 px, and the live site at the same widths. The reference shows no horizontal overflow at any width; its fonts fall back to Georgia and Arial because it ships no font files, so its line breaks are indicative, not exact.

### Decisions

| # | Topic | Conflict | Decision |
| --- | --- | --- | --- |
| V-1 | Home copy | The spec's seeded hero body, trust strip and services copy differ from the corrections | **Owner-approved changes to spec section 6 copy:** eyebrow "Rooted in South Louisiana" (the reference's "South Louisiana real estate" is superseded); hero body "Local knowledge. Personal guidance. A real estate experience centered around you."; buttons "Find Your Home" and "Let’s Talk About Selling"; trust line "Locally Owned · Personal Service · South Louisiana Expertise"; service cards "Buying a Home", "Selling Your Home", "Relocating Here" with the reference's one-line texts and link labels. The tagline is unchanged; it is only set on three lines with "with home." in italic. Copy the corrections do not mention (Karly feature, team, communities, guides, closing band) keeps its seeded spec wording; the reference's eyebrows for the Karly and team sections are added because the spec has none. Reference placeholder sentences ("Discover local places and practical resources.", "Practical guidance for your next move.") are not copy and are never seeded |
| V-2 | Three cards or four | The handoff asks for four service tiles (rentals as the fourth); the later correction asks for three | **Three**: Buy, Sell, Relocate. Rentals keeps its page, header item and footer link |
| V-3 | Navigation | Decision 7 above lists Buy, Sell, Relocate, Communities, Our Team, Guides with prominent Search Homes and Contact; the correction lists Buy, Sell, Relocate, Rentals, Explore, Our Team and a Contact button | The correction. "Explore" is the header label for `/communities`; if no community is published it points to `/guides`; if neither is live it is not rendered. Guides moves to the footer. Search Homes leaves the header; search is reached from the hero. **Items whose target is not live are still not rendered** (hide-when-blank is an owner requirement and a link to a 404 is a defect), so today the header shows Buy, Sell, Relocate, Rentals and Contact; Explore appears with the first published community or guide and Our Team with Karly's approved profile. Rejected: placeholder "coming soon" pages (copy nobody approved); always-visible links that 404 |
| V-4 | Hero proportions | Handoff: 50/50. Correction: about 46 % text, 54 % photograph | 46/54 from 768 px up, minimum height 600 px (growing to 760 px on very wide screens so the photo is not cropped to a strip at 1920). Stacked below 768 px, text first |
| V-5 | Hero with no photograph | S3: a page with no hero image uses the text-only hero. Handoff and correction: the photo must be present | Both hold. The component still falls back to text-only when a page has no image (inner pages may stay that way). On the home page a missing photo is a **defect**: V1 seeds one, and new launch gate **G9** requires the home hero and the three service cards to have photographs with recorded provenance |
| V-6 | Empty image slots | The handoff's slots are labelled grey boxes; the correction says never blank containers | **No image, no card.** Nothing ever renders an empty box, a tinted block, an icon, initials, an illustration or a generated image in place of a photograph. A service card without a photo is not rendered; a community or guide cannot be published without its card image; an agent cannot be approved without a portrait. A missing required photo is a blocker reported to the owner |
| V-7 | Agents on home | The reference shows Karly's feature and three agent cards; all three agents are unapproved and hidden | Unchanged gates. The Karly feature renders only when her profile is approved (which now requires her real portrait); the agent cards render when at least two agents are approved; `/our-team` and the nav item are live when one is. No text-only variant, no silhouette. Portraits are supplied by the owner (Karly, Angela, Sarah); stock or generated people are never used anywhere a visitor could take them for agents or clients. This tightens S4 ("no photo, no image element" becomes "no portrait, no approval") |
| V-8 | Primary hero button and the search service | "Find Your Home" goes to the external search, but `search.beautifuldayrealty.com` does not answer yet (checked 2026-12-08) and the link builder arrives in S8 | The button is always present. It links to the search home when a search link can be built (S8 built and `SearchBaseUrl` not blank) and to `/buy` otherwise. No request-time reachability probe. Gate G8 stands: before a deploy containing S8, the address answers or the setting is cleared. This is the one CTA that falls back instead of hiding, because the hero needs its primary action; all other search CTAs keep hide-when-blank |
| V-9 | Reference values that are not copied | The reference uses 17 px body text, `#555` and `#e5dfd6`, a 1280 px wrapper with 32/20 px margins, a wrapping nav, a 112 px header and a 180 px logo | Tokens stay as they are (18 px body, `--charcoal` hairlines, the existing container and gutter; no new colour). Header is 96–104 px with a 168 px logo per the correction. Navigation below 1024 px is the existing keyboard-accessible `<details>` menu with the Contact button kept in the header row, as the handoff README allows. These are the expected differences in the screenshot comparison |
| V-10 | Fonts | The handoff requires Cormorant Garamond italic; only the upright file is hosted, and synthesis of weight (not style) is disabled | A third self-hosted file, `cormorant-garamond-italic.woff2` (variable, 300–700, Latin). `font-synthesis: none`. Font budget stays 160 KB, now across three files. Its download needs the owner's approval |
| V-11 | Photography source | Spec section 11: stock "may fill lifestyle gaps only". Owner, 2026-12-08: use free stock (Unsplash or Pexels licence) for all non-agent slots, credits recorded | The owner's decision. Rules, slots and the credits ledger are in `PHOTO_CREDITS.md`. Provenance is stored on each `Media` row and in the ledger. Stock photographs ship in the repository and are loaded by a once-only photo seed set, so production gets them without a manual upload and an editor can replace them |
| V-12 | Copy changes reaching production | The seeder only inserts missing keys; production already holds the old hero body | Versioned **content update sets** (`content-updates.json`, `SeedSet` marker per set): a change applies once, and only where the stored text still equals the old seeded text, so an editor's wording is never overwritten |
| V-13 | Footer | The reference footer is a logo and an address; the live footer mixes all links in one list | Brand and address, **Services** and **Company** columns, optional Follow; Equal Housing, licence and the legal links (Privacy Policy, Accessibility) in the bottom row. The reference does not dictate otherwise |
| V-14 | Closing band | Reference headline repeats "Your next chapter starts here." | Keep the seeded "Let’s talk about what comes next." with "Contact Us"; adopt the reference's centred black layout |
| V-15 | Order of work | The team reference cannot be matched before the team page exists (S4) | V1 delivers the home page, shell and shared components. S4, S5 and S7 are amended to build their pages to the reference and carry their own screenshot comparisons |
| V-16 | Comparison widths | Handoff: 1440, 1024, 768, 390. Correction: 1920, 1440, 768, 390 | Compare at 1920, 1440, 768, 390; also check 1024 and 320 for overflow |

### Needs the owner

1. Approval to download the Cormorant Garamond italic font file (V-10).
2. Portraits of Karly, Angela and Sarah (3:4, see `PHOTO_CREDITS.md`), and each agent's profile approval.
3. Sign-off on the four stock photographs V1 selects (shown in the slice report before any deploy).
4. Confirmation of V-3: header items appear only when their pages are published.

## V3 visual restyle (2026-12-08)

Source: `docs/BDR-v3/` (reference, brief) and `docs/V3_IMPLEMENTATION_PLAN.md`. Supersedes the visual parts of V-1, V-2 (layout), V-4, V-9, V-13 and V-14. Business rules are unchanged.

| # | Topic | Decision |
| --- | --- | --- |
| V3-C1 | Communities and guides sections | Styling and markup contract built; sections render only when S5 and S7 supply content. Interim home page: hero, trust strip, services, story, agents, closing |
| V3-C2 | "Explore" in the header | Omitted until a community or guide is published (V-3 kept) |
| V3-C3 | Relocate and Rentals | Removed from the header; kept in the footer; Relocate is a service tile, Rentals the line under the tiles (Rentals later became a tile: V3-R1) |
| V3-C4 | Story and agent sections | Unchanged gates: broker public for the story, two or more agents for the grid |
| V3-C5 | Text-only agent cards | Not built (S4 rule: no portrait, no approval) |
| V3-C6 | Sarah's phone | Owner-verified; shown |
| V3-C7 | Home copy | The reference wording, applied by update set `content-4` (editor-changed blocks untouched) |
| V3-C8 | "Let's talk" | `tel:` when the brokerage phone is verified, otherwise `/contact`. Brokerage phone unknown, so `/contact` |
| V3-C10 | Contrast deviations | Eyebrow on linen `#6b5846`; focus ring keeps the reference 3 px `#b88947` and adds a 2 px ink inner ring on light surfaces |
| V3-C12 | Mobile header | Native details disclosure below 48rem (no script); desktop list from 48rem |
| V3-C16 | Reviews section | Removed |
| V3-K1 | Karly's story photograph | The fishing photograph on the boat (upload through admin; never committed), cropped to the 5:4 story frame |
| V3-H1 | Hero photograph | PROVISIONAL stock photograph, pending owner approval (`PHOTO_CREDITS.md`); seeded by set `photos-2`, replacing the retired porch photograph only where it is still the hero |
| V3-S1 | Mobile hero scrim (deviation from the reference) | Reference mobile scrim is 94% at the bottom to 33% at the top. Over the provisional photograph the eyebrow failed the measured 4.5:1 check at 33% | Mobile scrim runs 80% (bottom) to 68% (top) (`--scrim-m1`, `--scrim-m2`); the house stays visible in the lower right at 390 px. Desktop and tablet use the reference scrim unchanged. Tablet (900 px and below) anchors the photograph to its left edge and caps the lede at 420 px so text clears the house. Re-measure (`hero-contrast.txt`) whenever the hero photograph changes |
| V3-F1 | Footer grid | Reference footer is a logo and an address | Brand column plus only the link columns that have content (Services, Company, optional Follow), so no empty column |
| V3-R1 | Rentals card in the services grid | Owner asked for a fourth service card, Rentals (first titled Short-term rentals; renamed by the owner, set content-6), replacing the rental line under the tiles. The services grid is 4-up from 64rem (2 columns on tablet), via 	ile-grid--services. Copy: home.3.rentals.title/text/link (set content-5); photograph S4 (set photos-3) |

## S13: community grid and addresses

| # | Decision |
|---|---|
| A-1 | Editable web address per community. The internal id (`houma`, ...) stays the page key, block prefix and admin URL; only the public segment changes. No migration. |
| A-2 | Until saved, the address is made from the name. Seeded names slugify to today's slugs. |
| A-3 | Once saved, the address is stored and does not follow later name edits. |
| A-4 | Old addresses 301 forever, one hop, query kept. The internal id is always an old address. A hidden community's addresses answer 404. |
| A-5 | An address, old address or id of one community can never be taken by another. |
| A-6 | The count stays fixed at four. |
| L-1 | Layout options: cards in a row (2, 3 or 4) and card style (text, photos, featured). |
| L-2 | Layout is two unseeded content blocks (`community-home.columns`, `community-home.cards`); absent means today's behavior exactly. |
| L-3 | "Cards in a row" also applies to the `/communities` grid. |
| C-1 | Each card's link sits on the bottom edge of its row, on every `.tile`, CSS only (marked block in `site.css`, edits in `signature.css`). |
