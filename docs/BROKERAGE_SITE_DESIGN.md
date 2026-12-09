# Brokerage site design (`BeautifulDay.Web`)

Revised 2026-12-08 after the approved creative handoff (`DESIGN_DECISIONS.md` has the delta).

Marketing website for **Beautiful Day Realty, LLC**, 210 Edith St, Houma, LA 70360. Broker and owner: Karly Rodrigue. Canonical address: `https://www.beautifuldayrealty.com`. Read `ARCHITECTURE.md` first; its rules are not repeated here.

**The handoff (`beautiful-day-handoff/DESIGN_SPEC.md`, "the spec") is the authority for brand, tokens, sitemap, page sections, copy, component behaviour, form fields, SEO titles and imagery.** This file owns routes, visibility, data, behaviour and admin. An implementer needs both. Where layout or wording is in question, the spec wins; where data or behaviour is in question, this file wins.

## 1. Purpose and scope

- Present the firm and its four services: **buying, selling, relocating, vacation and short-term rentals**.
- Present the service area: Houma and communities across Terrebonne and Lafourche parishes, with a page for each of Houma, Bayou Cane, Thibodaux and West End.
- Be useful locally: six **guides** (flood zones and insurance, hurricane preparedness, schools, jobs, waterfront living, culture and food).
- Present the **team**: Karly Rodrigue, Angela Fanguy, Sarah Smith, each once approved.
- **Capture inquiries**: contact, home valuation, showing, relocation guide, per-agent, and (later) newsletter.
- **Send visitors to the listing search** by link. The site holds no listing data and has no search form.

Single tenant, single database. Every page is static SSR.

## 2. What is known vs. unconfirmed

| Item | Status | Treatment |
| --- | --- | --- |
| Legal name, address, broker name | Given | Seeded into `SiteSettings`; editable |
| Tagline | Decided: "Every beautiful day begins with home." | Seeded |
| Parishes served | Terrebonne, Lafourche (no third parish until confirmed) | Seeded in `AreasServedText` |
| Logo | Supplied: `beautiful-day-handoff/BeautifulDayRealty_logo.webp` (2000 x 990, silver on black) | Served unchanged from `wwwroot/images`; not an admin setting |
| Tokens, fonts | Decided by the spec | `site.css`; Cormorant Garamond and DM Sans self-hosted |
| Agents | Three, from `agents.json`, all `approved: false` | Seeded **unapproved**; nothing about them is public until approved in admin |
| Agent phone numbers | Candidates only (`phoneCandidate`; Sarah has none) | Stored in `Agent.Phone` with `PhoneVerified = false`; never rendered until verified |
| Brokerage phone, email, hours | Unconfirmed | Blank in the seed. Blank hides the element |
| Licence numbers, required advertising wording | Unconfirmed | Editable fields; a launch gate (section 10) |
| Statistics | Out of scope permanently | No entity, no section |
| Testimonials | None supplied | None seeded; the home section renders only when one is published |
| Community and guide copy | Briefs from the spec | Seeded **unpublished**; published by Karly after review |
| Privacy policy | Draft sentence only | Seeded; approval is a launch gate |
| Photographs | None | Images are optional everywhere; a missing image is omitted, never substituted |
| Search service address | Blank until the search site is live (S8; then `https://search.beautifuldayrealty.com`) | `SiteSettings.SearchBaseUrl`, initial value from `Search:DefaultBaseUrl` (blank in Production and Development since S8); editable; blank hides every search CTA |

Seed copy is the spec's copy. It states no numbers, awards, years in business or response times. Phone numbers are data, never literals in Razor or code outside the seeder's JSON.

## 3. Pages

### 3.1 Routes

Public pages are exactly the spec's sitemap (spec section 5); sections, headlines, body copy and CTAs are in spec section 6.

| Route | Content | Live when |
| --- | --- | --- |
| `/` | Hero; trust strip; four service cards; Meet Karly; agent cards; community grid; guide cards; reviews; closing band | Always (sections per 3.2) |
| `/buy`, `/sell`, `/relocate`, `/rentals` | Service pages | Its `SitePage.Published` (seeded true) |
| `/our-team` | Intro, portrait cards, closing CTA | At least one approved agent |
| `/our-team/{slug}` | Profile, service areas, agent inquiry form | That agent is approved |
| `/communities` | Hero, community cards, CTA | At least one published community |
| `/communities/{slug}` | Hero, practical guide, CTA | That community is published |
| `/guides` | Intro, article grid, newsletter | At least one published guide |
| `/guides/{slug}` | Header, body, sources, CTA | That guide is published |
| `/home-valuation`, `/showing`, `/relocation-guide`, `/contact` | Intro and form; contact panel | Always |
| `/privacy`, `/accessibility` | Text pages | Always |

Engineering routes (not in the spec, not in navigation):

| Route | Purpose |
| --- | --- |
| `/thanks/{kind}` | Post/Redirect/Get confirmation; `kind` is `contact`, `valuation`, `showing`, `relocation-guide`, `agent` or `newsletter`; `noindex`; shows the spec's success copy |
| `/media/{name}` | Uploaded photo derivatives |
| `/sitemap.xml`, `/robots.txt`, `/healthz` | Generated |
| `/admin/*`, `/account/*` | Admin host only |
| `/internal/run/{job}` | Token-protected job trigger |
| `/internal/diag` | Token-protected hosting diagnostics (slice D1) |
| not-found and error pages | Friendly 404 with links to home, contact and (when configured) search; generic 500 |

Agent slugs, community slugs and guide slugs are the spec's and are seeded. A route that is not live returns 404.

### 3.2 Visibility rules (hide-when-blank)

One service, `LiveRoutes`, answers "is this route live?" from the database (cached with the content). Every rule below is covered by an integration test.

1. A navigation item, footer link, card or CTA whose target route is not live is not rendered. On a fresh database that removes **Our Team**, **Communities** and **Guides** from the navigation.
2. A section whose content is a list renders only when the list has items: home "Meet Karly" needs the broker approved; home agent cards need at least two approved agents; home community grid and guide cards need at least one published item; home reviews need at least one published testimonial.
3. A fact renders only when filled: brokerage phone, email, hours, licence line, social links. An agent's phone needs `PhoneVerified`. An agent's email is used for routing and is never displayed.
4. An image renders only when one is set. Heroes fall back to a text-only layout; cards drop the image; no initials, illustrations or stock stand-ins.
5. Search CTAs render only when `SearchBaseUrl` is set. Where the spec pairs "Search Homes" with a second CTA, the second one stands alone.
6. The newsletter block on `/guides` renders only when `NewsletterEnabled` (off until slice S11).
7. An agent profile's service-areas section renders only when the agent has areas.

### 3.3 Chrome

- **Header** (black, class `site-header surface-dark`, not sticky): logo as the home link; nav **Buy, Sell, Relocate, Rentals, Communities, Our Team, Guides** (rule 1 applies); **Search Homes** button (rule 5) and **Contact** button. Below 64rem the nav collapses into a native `<details>` menu; the logo, Search Homes and the menu toggle stay visible. Current page carries `aria-current="page"`. Skip link first.
- **Notice bar** (section 4, `SiteNotice`): plain text above the header when active.
- **Footer** (black): logo; legal name and address through `NapBlock`; phone, email, hours when filled; service links; community and guide links when live; privacy and accessibility; Equal Housing Opportunity statement; licence and disclosure line when filled; social links when filled.
- **Breadcrumbs** on every page below the top level.
- **Logo**: `<img src="/images/BeautifulDayRealty_logo.webp" width="2000" height="990" alt="Beautiful Day Realty, LLC">` sized by the `.brand-logo` rule; the home link has `aria-label="Beautiful Day Realty, home"`. It appears only on black.

## 4. Data model

All tables have `Id`, `CreatedUtc`, `UpdatedUtc`.

- **`SiteSettings`** (single row): `LegalName`, `DisplayName`, `Tagline`, `Street`, `City`, `State`, `Postal`, `AreasServedText` (one area per line; seeded "Terrebonne Parish", "Lafourche Parish"), `Phone`, `PhoneVerified`, `Email`, `HoursText`, `LicenseText`, `EqualHousingText` (seeded with the standard statement), `LeadNotifyEmails`, `SendAcknowledgements` (default **false**), `NewsletterEnabled` (default false), `PrivacyVersion` (blank until the policy is approved; stored with each lead), `FacebookUrl`, `InstagramUrl`, `GoogleBusinessProfileUrl`, `SearchBaseUrl` (initial value from configuration key `Search:DefaultBaseUrl`), `SearchAccountKey` (blank), `SearchSendReturnUrl` (default true), `AnalyticsSnippetEnabled` (default false).
- **Site notice** (S9, `S9_SITE_NOTICE_DESIGN.md` replaces the former `SiteNotice` table): five content blocks (`notice.text`, `notice.link.url`, `notice.link.label`, `notice.tone`, `notice.until`), no table. Active when the text is filled and the stored expiry is later than now, decided at render time.
- **`SitePage`**: `Key` (`home`, `buy`, `sell`, `relocate`, `rentals`, `our-team`, `communities`, `guides`, `home-valuation`, `showing`, `relocation-guide`, `contact`, `privacy`, `accessibility`; fixed set), `Title` and `MetaDescription` (seeded from spec section 10), `HeroMedia`, `Published` (only `buy`, `sell`, `relocate`, `rentals` can be switched off).
- **`ContentBlock`**: `Key` (unique), `Text`. Section copy is keyed `{page}.{n}.headline` and `{page}.{n}.body`, where `n` is the section number in spec section 6 (for example `home.1.headline`); also `thanks.{kind}.body` (spec section 8 success copy), `ack.{kind}.subject`, `ack.{kind}.body`, `privacy.body`, `accessibility.body`, and the shared blocks reused across pages (`community.2.*`, `community.3.*`, `guide.cta.*`, `form.panel.*`). Body text passes through `SafeText`.
- **`Faq`**: `PageKey`, `Question`, `Answer`, `SortOrder`, `Published`. Seeded: the one `/sell` question from the spec, published.
- **`Agent`**: `Name`, `Slug`, `Role`, `Bio`, `AreasText` (one per line), `Phone`, `PhoneVerified`, `Email` (routing only), `LicenseText`, `PhotoMedia`, `ProfilePhotoMedia` (optional larger portrait for the profile page and, for the broker, the home feature; falls back to `PhotoMedia`), `IsBroker`, `SortOrder`, `Approved`, `MetaDescription`. Seeded from `Data/Seed/agents.json`: `phoneCandidate` → `Phone`, `phoneVerified` → `PhoneVerified`, `approved` → `Approved`, `areas` → `AreasText`; **`bio` is not imported: `Bio` is seeded blank and stays blank until the agent's own text is entered in admin** (`S4_TEAM_DESIGN.md` T-2); Karly `IsBroker`, order Karly, Angela, Sarah.
- **Communities** (S5): there is no `Area` table. A community is one `SitePage` row (`community-{slug}`) plus `ContentBlock` rows (`community-{slug}.*`); see `S5_COMMUNITIES_DESIGN.md` (section 3). Houma, Bayou Cane and Thibodaux are seeded published and West End unpublished (S5 C-2); the search query (S8) is stored as block `community-{slug}.search`.
- **Guides** (S7): there are no `Guide` or `GuideSource` tables. A guide is one `SitePage` row (`guide-{slug}`) plus `ContentBlock` rows (`guide-{slug}.*`: title, summary, article, author, reviewed date, sources); see `S7_GUIDES_DESIGN.md` (section 3). The six guides are seeded unpublished, and a guide is public only when it is published and passes `Guide.Problems()` (reviewed date set, every source with an https address).
- **`Testimonial`**: `Quote`, `Attribution`, `SortOrder`, `Published`. None seeded.
- **`Lead`**: `Kind` (`Contact` | `Valuation` | `Showing` | `RelocationGuide` | `Agent` | `Newsletter`), `AgentId?`, `Interest` (`Buy` | `Sell` | `Relocate` | `Rentals` | `Other`), `Name`, `Email`, `Phone`, `Message`, `PreferredContact` (`Call` | `Text` | `Email`), `Extra` (JSON for kind-specific fields), `SourcePath`, `ReferrerHost`, `UtmSource`, `UtmMedium`, `UtmCampaign`, `ConsentText`, `PrivacyVersion`, `Status` (`New` | `Contacted` | `Closed` | `Spam`), `Notes`, `IpHash`.
- **`OutboxEmail`**: `LeadId?`, `To`, `Subject`, `Body`, `Attempts`, `SentUtc`, `LastError`.
- **`Media`**: `FileName`, `ContentType`, `Bytes`, `Width`, `Height`, `Alt`, `IsDecorative`, `FocusX`, `FocusY` (focal point, each 0, 25, 50, 75 or 100; default 50; applied as CSS classes when a photograph is cropped, `S4_TEAM_DESIGN.md` T-7). Uploads generate WebP derivatives at 480/800/1200/1600/2000 px wide (never upscaled); pages reference derivatives through `srcset` with explicit dimensions, eager for the hero only.
- Identity tables (admin users only; role `Admin`).

Removed from the earlier design: `Stat`, `SearchShortcut`, `FeaturedListing`, `DriveTime`, `ServicePage`, logo slots, brand colour settings, review-profile URLs, `ShowDayLine`.

## 5. Lead capture

> Implemented in S6; the build design is `S6_LEAD_CAPTURE_DESIGN.md` (storage, outbox email, spam rules, admin) and the deployment keys are in `DEPLOYMENT_RUNBOOK.md` section 1.5.

Fields, required rules and success copy: spec section 8. The forms:

| Form | Route | Kind | Required | Optional |
| --- | --- | --- | --- | --- |
| General inquiry | `/contact` (accepts `?interest=buy\|sell\|relocate\|rentals` and `?agent={slug}` to preselect) | `Contact` | Name, email or phone, interest, message | Agent (approved agents only), preferred contact |
| Valuation | `/home-valuation` | `Valuation` | Name, email or phone, property address | Beds, baths, condition, timeline, notes |
| Showing | `/showing` | `Showing` | Name, email or phone, property address or listing ID, preferred day and time (text) | Alternate time, agent, notes |
| Relocation guide | `/relocation-guide` | `RelocationGuide` | Name, email | Current city, move timeframe, target area, phone, questions |
| Agent inquiry | `/our-team/{slug}` | `Agent` | Name, email or phone, message | Interest, preferred contact |
| Newsletter | `/guides` (S11 only) | `Newsletter` | Email, subscription consent tick | First name |

Mechanics:

1. GET renders the form with an antiforgery token, a honeypot field (hidden from assistive technology), a signed render timestamp, and hidden `utm_*` fields copied from the query string. Visible labels; required fields marked "(required)" with the marker explained; correct `type`, `inputmode` and `autocomplete`. A consent line under the button links the privacy policy; no marketing tick box on inquiries.
2. POST validates: the table above, lengths, phone required when the preferred contact is Call or Text, agent slug against approved agents, `LeadGuard` (honeypot empty, at least 3 seconds since render, token not older than 2 hours), rate limit 5 posts per IP per 10 minutes. Validation errors re-render the page with an error summary linked to the fields, inline messages, `aria-invalid`, and every value preserved.
3. Honeypot or too-fast posts get the normal thank-you page and are stored as `Spam` with no email.
4. A valid lead is saved. Only after the save succeeds: an `OutboxEmail` is queued to `LeadNotifyEmails` and, when the lead has an agent with an `Email`, to that agent; when `SendAcknowledgements` is on, the lead has an email and the `ack.{kind}.body` block is filled, a plain-text acknowledgement is queued to the visitor (first name and brokerage name only; it never echoes the message). Then redirect to `/thanks/{kind}` (`/thanks/agent?agent={slug}` so the copy can name the agent).
5. If the save fails the page re-renders with a recoverable error and the entered values; it never claims success.
6. With `LeadNotifyEmails` blank the lead is still saved and the admin dashboard shows a warning.
7. No lead content appears in any URL or analytics. No response-time promise is printed.
8. The relocation form promises a reply, not a download, until a guide document exists.
9. **Newsletter** (S11): double opt-in. The post stores a pending subscriber and queues a confirmation email with a signed link; only a confirmed address is exportable; every confirmation email and the privacy page explain how to unsubscribe, and a signed unsubscribe link works without sign-in. Consent time and `PrivacyVersion` are stored. The site still sends no newsletters.

Admin inbox: list with filters by status and kind, detail view, status change, notes, CSV export; counts by kind, month and source.

## 6. Linking to the listing search

The search is a separate service reached only through `docs/contracts/SEARCH_URL_CONTRACT.md` (version 1). All links come from `SearchContract/SearchLinkBuilder`; no Razor file concatenates a search URL. There is no search form, no redirect endpoint, no shortcut chips and no listing cards on this site.

| Touchpoint | Link |
| --- | --- |
| **Search Homes** (header, home hero, `/buy` hero, 404 page) | `{SearchBaseUrl}/` |
| **Search {Community} Homes** (community hero) | `{SearchBaseUrl}/search?{Area.SearchQuery}` when the admin has entered a query; otherwise `{SearchBaseUrl}/` |

- `Area.SearchQuery` is blank in the seed. An admin pastes a query or a full search URL after checking it on the live search; `SearchQueryWriter` stores the canonical form (`account`, `returnUrl` and `page` stripped, unknown parameters dropped) or refuses it with a reason. This is the spec's "deep links only after verification".
- `SearchBaseUrl` must be an `https` origin with no path, query or trailing slash; anything else is refused on save.
- When `SearchSendReturnUrl` is true each link carries `returnUrl=<Site:CanonicalOrigin + current path>`; a non-https origin (development) adds none.
- When `SearchAccountKey` is set, links carry `account=<key>`.
- Links are ordinary anchors, same tab, with link text that says where they go.

## 7. Admin (`/admin`, admin host only, static SSR forms)

Dashboard (new leads, setup checklist, drafts awaiting review), **Leads**, **Site settings**, **Site notice**, **Pages** (titles, descriptions, hero image, publish toggle for the four service pages), **Content** (blocks grouped by page), **FAQs**, **Team** (photo, order, approve, verify phone), **Communities**, **Guides** (with sources and reviewed-on), **Testimonials**, **Account**.

- The setup checklist shows **launch gates** (section 10) separately from recommended items.
- Approving an agent shows a confirmation listing exactly what will become public (name, role, bio, areas, photo, and the phone only if verified).
- Image upload requires alt text or "decorative".
- Community and guide editors show the reminder: "Describe the place, not the people. No school ratings."
- Every edit takes effect on the next request. Settings and content are read through a memory cache (60 seconds, invalidated on save).
- Admin has its own small stylesheet (`wwwroot/css/admin.css`) built on the same tokens; it is not loaded by public pages.

## 8. SEO

- Per-page `<title>` and meta description from `SitePage` (spec section 10 values). Patterns for data-driven pages: `{Name} | Beautiful Day Realty` (agents), `{Name} Real Estate & Community Guide | Beautiful Day Realty` (communities), `{Title} | Beautiful Day Realty` (guides).
- Canonical URLs on `Site:CanonicalOrigin`: lower-case path, query, fragment and trailing slash removed (`Seo/PageMeta.cs`). Open Graph and `twitter:card` tags on every indexable page (not thank-you, not-found, error); the image is the page's own photograph, else the home hero photograph, else the logo file (S10 H-5). `theme-color` is black.
- JSON-LD, built only from filled fields: the brokerage `RealEstateAgent` node on `/` and `/contact` exactly as `brokerage.schema.template.json` (plus `telephone`, `email` and `sameAs` when those settings are filled, the phone only when verified); `Person` linked to the brokerage on approved agent profiles; `BreadcrumbList` on inner pages; `Article` on published guides. No rating, review or FAQ markup.
- **NAP single source:** name and address are rendered only by `NapBlock` and the JSON-LD builder, both from `SiteSettings`.
- `sitemap.xml` (built by `Seo/SiteMap.cs`) lists exactly the live routes of section 3.1 (not `/thanks`, not admin), with `lastmod`, and exists only when the response is indexable (404 otherwise); `robots.txt` carries the `Sitemap:` line only then. `robots.txt` disallows `/thanks/`, `/admin`, `/account` and `/internal`.
- Indexing is closed until launch: unless the environment is Production, `Site:LaunchApproved` is true and the host is the canonical host, every response carries `X-Robots-Tag: noindex, nofollow`, every page carries `noindex`, and `robots.txt` is `Disallow: /` (slice D1).

## 9. Accessibility and performance

WCAG 2.2 AA per spec section 10 (keyboard, skip link, logical headings, visible focus not obscured, accessible names, error association, status announcements, 320 px reflow, 200% text and 400% browser zoom, reduced motion, 24 px minimum targets with 44–48 preferred, meaningful alt text). Verified by the axe sweep on every public route plus the manual pass in `ARCHITECTURE.md` section 6. Budgets: `ARCHITECTURE.md` section 7. Contrast pairs are the spec's table; silver is never body text on ivory and never the only field boundary.

Copy rules that stay in force for admin-entered text: describe places and homes, never people; no school rankings, safety claims or steering; no insurance premiums, percentages or "does not flood" statements; testimonials only verbatim, with permission.

## 10. Launch gates and open questions

Launch gates (the admin checklist reports "not ready to launch" while any is open; none blocks building):

- G1. Brokerage phone entered and marked verified.
- G2. Licence and brokerage disclosure line as the Louisiana Real Estate Commission requires (Karly supplies the wording).
- G3. Privacy policy approved (`PrivacyVersion` set).
- G4. Lead notification address set and production mail configured and tested.
- G5. Karly's profile approved.
- G6. DNS for `www`, apex redirect and `admin` in place; `Site:CanonicalOrigin` set.
- G7. The owner's approval to launch, recorded by setting `Site:LaunchApproved` to `true`. (An early, unindexed deploy does not need this gate; each deploy still needs the owner's instruction.)
- G8. The address in `SearchBaseUrl` answers over https and shows the firm's search, or the setting is cleared so no search CTA renders.
- G9. The home hero and the three home service cards each have a photograph whose provenance is recorded (`Media.Source` not `Unknown`; stock entries in `docs/PHOTO_CREDITS.md`). No agent portrait is stock. (`DESIGN_DECISIONS.md` V-5, V-6.)

Open questions for Karly (spec section 12 is the full list):

- Q1. Each agent: licence line, role, biography, portrait, direct phone, email for routing. Sarah's phone (the candidate matched Karly's and was not recorded).
- Q2. Brokerage phone, public email, office hours; whether 210 Edith St is a public, staffed office.
- Q3. What "West End" means locally; whether a third parish is served.
- Q4. Rental service scope (the `/rentals` page can be switched off).
- Q5. Approved client reviews and permissions, if any.
- Q6. Review of community and guide copy, with verified official links, before each is published.
- Q7. Favicon: approval to use the key cropped from the logo.
- Q8. Newsletter: wanted, and at what cadence? (Off until answered.)
- Q9. Photography (spec section 11 shot list).
