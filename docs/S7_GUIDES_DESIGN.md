# S7 design: guides

Written 2026-12-08 by the architect for a Sonnet implementer. Built after S6 and S5. Read `ARCHITECTURE.md`, `BROKERAGE_SITE_DESIGN.md` (BD), the handoff spec sections 6 (`/guides*`) and 9, `V3_IMPLEMENTATION_PLAN.md` section 3.6, and `S5_COMMUNITIES_DESIGN.md` (this slice reuses its storage pattern, `TextTile` and `CopyRules`). **Where this file and BD, `BUILD_SLICES.md` or the V1/V3 amendments disagree, this file wins.** American English throughout.

## 1. What S7 delivers

- `/guides` and `/guides/{slug}` for six guides, with author, reviewed date, a "not advice" notice, a sources panel, related guides and a closing CTA.
- Home section 7 (three text links) and the "Read Our Guides" links that already exist on `/buy`, community pages and the thank-you page.
- Admin: a Guides screen with a rendered preview, sources, reviewed date and publish rules.
- A print stylesheet for guide pages.
- **All six guides are seeded as drafts (unpublished).** Nothing about guides is public until the owner reviews a guide and publishes it in admin.
- **No migration.**

## 2. Decisions

| # | Decision | Why |
| --- | --- | --- |
| G-1 | No `Guide` / `GuideSource` tables. A guide is one `SitePage` row (`guide-{slug}`) plus `ContentBlock` rows (`guide-{slug}.*`), read through a typed `Guide` record; the six slugs are fixed in `GuideCatalog` | No schema change; the spec fixes the six guides |
| G-2 | **Draft until approved.** Seeded `Published = false`. A guide is public only when it is published **and** has a title, a body, an author, a valid reviewed date, and at least one source with every source carrying an `https` address. The rule is computed when reading, so no editing path can bypass it | Owner constraint; BD section 4 |
| G-3 | The article bodies in section 9 are the architect's drafts: general, factual, with no figures, premiums, percentages, rankings or promises. They are seed data. **The implementer copies them verbatim and writes no guide copy.** | "No fabricated statistics or legal/insurance claims" |
| G-4 | Every guide page shows the notice block `guide.notice` ("general information, not legal, insurance, financial or engineering advice") above the body | Owner constraint |
| G-5 | Author is seeded as "Beautiful Day Realty" (the firm), not a person. The reviewed date is seeded blank; only the owner's review sets it | No invented byline; the date is the owner's attestation |
| G-6 | Source addresses in the seed are **candidates** written from the architect's memory. The implementer checks each one (section 9.7). They are never shown publicly until the owner publishes the guide, and the editor tells the owner to open every link first | Links must be verified before publication (spec section 9) |
| G-7 | No photographs on guides in v1: index and home use text entries (V3), the article has no hero image. `SitePage.HeroMediaId` still works if the owner later picks one in the editor (compact photographic intro) | V3 amendment; no approved photographs |
| G-8 | No newsletter block on `/guides` (S11 deferred) | Owner |
| G-9 | `Article` JSON-LD is added by S10, not here | Keeps slices separate |

## 3. Data (no migration)

### 3.1 Storage

| What | Where |
| --- | --- |
| Existence, browser title, meta description, optional hero photograph, published flag | `SitePage` with `Key = "guide-{slug}"` |
| Title (`h1`) | block `guide-{slug}.1.headline` |
| Summary (lede; also the text on cards) | block `guide-{slug}.1.body` |
| Article body (`SafeText`) | block `guide-{slug}.2.body` |
| Author | block `guide-{slug}.author` |
| Reviewed date | block `guide-{slug}.reviewed`, ISO `yyyy-MM-dd` or blank |
| Sources | block `guide-{slug}.sources`: one source per line, `Label \| https://address` (the address part may be blank in a draft) |

### 3.2 `Common/Guides.cs`

```csharp
public static class GuideCatalog
{
    /// Display order (spec section 9: flood, relocation-related and waterfront guides first).
    public static readonly IReadOnlyList<string> Slugs =
        ["flood-zones-insurance", "hurricane-preparedness", "waterfront-living", "schools", "jobs", "culture-food"];
    public static string PageKey(string slug) => "guide-" + slug;
    public static bool IsKnown(string slug);
}

public sealed record GuideSource(string Label, string Url);   // Url "" when not yet filled

public sealed record Guide(string Slug, string? Title, string? Summary, string? Body, string? Author, DateOnly? ReviewedOn, IReadOnlyList<GuideSource> Sources, SitePage Page)
{
    public string Path => "/guides/" + Slug;
    public IReadOnlyList<string> Problems();      // what stops it from being public; empty when nothing does
    public bool IsPublic => Page.Published && Problems().Count == 0;
}

public static class GuideText
{
    public static IReadOnlyList<GuideSource> ParseSources(string? text);   // split lines, split at the LAST " | " or "|", trim both parts, skip blank lines
    public static string WriteSources(IEnumerable<GuideSource> sources);
    public static string ReviewedLabel(DateOnly d);                         // "Reviewed December 2026" (en-US month name, year)
    public static string IndexDescription(SiteSnapshot snap);              // see 4, rule 3
}
```

`Problems()` (wording is shown in admin): "The title is blank." / "The article text is blank." / "The author is blank." / "The reviewed date is missing or not a date." / "There is no source." / "The source \"{label}\" has no address." / "The address of \"{label}\" must start with https://." / "The reviewed date is in the future." (compared with today in America/Chicago is unnecessary: compare with UTC today plus one day).

`SiteSnapshot` gains `Guides` (every catalog guide whose page exists, catalog order), `PublicGuides`, `PublicGuide(slug)`.

### 3.3 Seed

`Seeder.Pages`: six rows, inserted when missing, **`Published = false`**:

| Key | Title | Meta description |
| --- | --- | --- |
| `guide-flood-zones-insurance` | Flood zones and insurance in South Louisiana \| Beautiful Day Realty | Understand flood maps and insurance questions before buying. |
| `guide-hurricane-preparedness` | Preparing your home for hurricane season \| Beautiful Day Realty | Plan ahead for storm season and protect important records. |
| `guide-waterfront-living` | What to know about bayou and waterfront living \| Beautiful Day Realty | Explore the practical considerations of owning waterfront property. |
| `guide-schools` | Finding school information in Terrebonne and Lafourche \| Beautiful Day Realty | Find official school information and verify attendance boundaries. |
| `guide-jobs` | Working in South Louisiana \| Beautiful Day Realty | Explore local employment resources and commute considerations. |
| `guide-culture-food` | Discover South Louisiana food, culture and festivals \| Beautiful Day Realty | Explore the traditions and local experiences that make South Louisiana distinctive. |

`content.json` shared keys:

| Key | Text |
| --- | --- |
| `guides.1.headline` | Local knowledge\nworth sharing. |
| `guides.1.body` | Useful information for making informed decisions about your next move. |
| `guides.2.headline` | Explore our guides |
| `guides.2.body` | Browse practical resources on homeownership, local life and relocation. |
| `guide.notice` | This guide is general information, not legal, insurance, financial or engineering advice. Rules, maps and coverage change, and every property is different. Confirm details with the appropriate licensed professional or agency before you make a decision. |
| `guide.2.headline` | What to know |
| `guide.3.headline` | Where to learn more |
| `guide.related.headline` | More guides |
| `guide.cta.headline` | Have questions about a particular property? |
| `guide.cta.body` | We can help you identify questions to discuss with the appropriate professionals. |

Per guide: `.1.headline`, `.1.body`, `.2.body`, `.author` ("Beautiful Day Realty"), `.reviewed` (blank: do not seed the key, or seed `""`), `.sources`; texts in section 9. In JSON, body line breaks are `\n`; a blank line between blocks is `\n\n`.

No update set (no existing text changes). The existing blocks `home.7.eyebrow` and `home.7.headline` are used as they are.

## 4. Routes and visibility

`LiveRoutes`: add `guides` to `Implemented`; live when its page is published and `PublicGuides.Count > 0`. A key starting `guides/` is live when `PublicGuide(rest)` is not null.

Rules (each tested):

1. Fresh database: `/guides` and all six slugs are 404; no "Guides" in the footer; no "Read Our Guides" anywhere; home section 7 absent; no guide title or summary in any public HTML.
2. A guide that is published but fails a `Problems()` check is still 404 and unlinked (and admin says why).
3. `/guides` meta description: the stored one unless it mentions a topic whose guide is not public; simplest correct rule: when fewer than all six are public, use "Practical guides to buying, owning and living in South Louisiana from Beautiful Day Realty." (constant in `GuideText`); when all six are public, the stored one.
4. Header "Explore" points to `/guides` only when no community is public (existing rule). Footer Company "Guides" appears with the first public guide.
5. A source is rendered only with an `https` address; link text is the label; `ExternalLink` adds the hidden "({label}, external site)" text and `rel="noopener noreferrer"`.
6. Unpublishing returns the page to 404 and removes every link to it on the next request.

## 5. Pages

### 5.1 `/guides` (`Pages/Guides.razor`, `LivePageBase`, key `guides`)

1. `PageHead` (with the computed description), `Breadcrumbs` ("Guides").
2. Text `Hero`: `guides.1.headline` (last line italic), `guides.1.body`.
3. `section.section > .container`: `<h2>` `guides.2.headline`, `RichText` `guides.2.body`, `TileGrid` of `TextTile` per public guide: title = guide title, text = summary, link label "Read the guide", `HiddenLinkText` = the title (so each link is distinguishable), href = path.
4. `ClosingBand` with `guide.cta.headline`, `guide.cta.body`, `<Cta Href="/contact">Contact Us</Cta>`.

### 5.2 `/guides/{slug}` (`Pages/GuidePage.razor`)

Pattern of `AgentProfile.razor`: `PublicGuide(Slug)` or `Navigation.NotFound()`.

```html
<PageHead PageKey="guide-{slug}" />
<Breadcrumbs: Guides (/guides) / {title} />
<article class="guide">
  <header class="section guide__header"><div class="container"><div class="reading">
    <h1>{title}</h1>
    <p class="hero__lede">{summary}</p>
    <p class="guide__meta">By {author} · <time datetime="2026-12-08">Reviewed December 2026</time></p>
  </div></div></header>
  <section class="section guide__body"><div class="container"><div class="reading">
    <p class="guide__notice">{guide.notice}</p>
    <h2>{guide.2.headline}</h2>
    <RichText Text="{body}" />          <!-- "## " lines become h3 under this h2 -->
  </div></div></section>
  <section class="section surface-linen guide__sources"><div class="container"><div class="reading">
    <h2>{guide.3.headline}</h2>
    <ul class="resource-links"> <li><ExternalLink Href Destination="{label}">{label}</ExternalLink></li> … </ul>
  </div></div></section>
</article>
<section class="section guide__related">            <!-- only when another guide is public -->
  <div class="container"><h2>{guide.related.headline}</h2>
  <ul class="tile-grid link-rule-list"> up to three other public guides, catalog order, starting after this one and wrapping: <li><a href>{title}<span aria-hidden="true"> →</span></a></li> </ul></div>
</section>
<ClosingBand guide.cta.* → Contact Us />
```

- When the guide's page has a hero photograph (owner's later choice), use `Hero` variant 2 for the header instead of the text header; the meta line then sits at the top of the body section.
- `h1` on the `h2` scale like other inner pages (existing rule for inner `h1`s).
- New CSS (tokens only): `.guide__meta` (`font-size:.875rem`, `color:var(--accent)` on ivory; measure contrast: `#75614e` on `#faf8f4` is above 4.5), `.guide__notice` (left rule `3px solid var(--rule-strong)`, padding-left, `font-size:.9375rem`), spacing for `h3` inside `.guide__body`.
- **Print** (`@media print`, added to the existing block): hide `.breadcrumbs`, `.site-footer`, `.closing-band`, `.guide__related`, `.notice-bar`; header prints as text; `.guide__sources a::after { content: " (" attr(href) ")"; }` so printed sources show their addresses; `h2, h3 { break-after: avoid; }`.

### 5.3 Home section 7 (`Pages/Home.razor`)

Replaces the `home.7` draft stub. Renders when `Snap.PublicGuides.Count > 0`:

```html
<section class="section"><div class="container">
  <SectionIntro Eyebrow="home.7.eyebrow" Headline="home.7.headline" />
  <ul class="tile-grid link-rule-list"> first three public guides: <li><a href="/guides/{slug}">{title}<span aria-hidden="true"> →</span></a></li> </ul>
  <p class="section-more"><a class="tile__link" href="/guides">All guides →</a></p>      <!-- only when more than three are public -->
</div></section>
```

No photographs. With none public and `Drafts.Enabled`, keep the text draft.

### 5.4 Storm link (for S9)

Nothing to build here; S9 reads `Snap.PublicGuide("hurricane-preparedness")`.

## 6. Admin

`AdminLayout.Links`: add `("/admin/guides", "Guides")` after Communities.

### 6.1 `/admin/guides` (`GuideIndex.razor`)

Table: title, address, status ("Public", "Draft", or "Published but not shown:" plus the problems), reviewed date, Edit and Preview links. Lede: "A guide becomes public only after you have reviewed it: set the reviewed date, check every source link, then tick Published."

### 6.2 `/admin/guides/{slug}` (`GuideEdit.razor`)

Reminder at the top: "General information only. No premiums, prices, percentages or statistics; no promise that a property will or will not flood; no school ratings; describe places, not people. Open every source link before publishing."

| Field (id) | Stored in | Rules |
| --- | --- | --- |
| Title (`Headline`) | `.1.headline` | Required, max 200 |
| Browser title (`Title`) | `SitePage.Title` | Required, max 200 |
| Search description (`MetaDescription`) | `SitePage.MetaDescription` | Max 500 |
| Summary (`Summary`) | `.1.body` | Max 500 |
| Article (`Body`) | `.2.body` | Max 20,000; 24 rows; hint lists the `SafeText` marks ("## Heading", "- item", "**bold**", "[label](/path or https://…)") |
| Author (`Author`) | `.author` | Max 100 |
| Reviewed on (`ReviewedOn`) | `.reviewed` | `<input type="date">`; blank allowed while a draft; not in the future |
| Sources (`Sources`) | `.sources` | Text area, one per line `Label \| https://address`; max 20 lines; each address, when present, must pass `SettingsValidator.IsHttpsUrl`; hint with an example line |
| Hero photograph (`HeroMediaId`) | `SitePage.HeroMediaId` | None (default) or a `Media` whose `Source` is not `Unknown` |
| Published (`Published`) | `SitePage.Published` | See below |

Save rules:

- Field errors (length, date format, a source address that is present but not `https`) always block the save.
- `CopyRules.Find` over Title, Summary and Article blocks the save, naming the phrase. S7 adds to the list: "guaranteed", "will not flood", "flood-proof", "risk-free", "cheapest", "lowest premium", "best school", "#1". It also blocks any `%` character and any `$` followed by a digit in the article (message: "Guides must not state percentages or dollar figures.").
- With **Published** ticked, the edited values must have no `Problems()`; otherwise the save is refused and the problems are listed (the other edits are not lost: the form re-renders with them). Unticked, a draft saves with gaps.
- Upsert blocks, `Content.Invalidate()`, redirect with the saved notice.

### 6.3 `/admin/guides/{slug}/preview` (`GuidePreview.razor`)

Admin layout; banner "Preview. This is how the guide will read. It is not public until it is published." Renders title, summary, meta line (or "Not reviewed yet"), notice, body through `RichText`, and the sources as links (a source without an address is shown as text with "(no address yet)"). Lets the owner read a draft exactly as formatted without exposing it. Works for drafts and public guides alike. `no-store` and the admin-host rule apply as for all `/admin` paths.

### 6.4 Generic screens

`PagesList` and `ContentGroups` leave out keys and groups starting with `guide-` (same filter as `community-`). The shared groups `guides` and `guide` stay in Content. Dashboard gains a "Guides" panel: "{n} public, {m} drafts. Review guides."

## 7. Accessibility

- `<article>` with one `h1`; body headings are `h3` under the "What to know" `h2`; sources and related sections have their own `h2`.
- `<time datetime>` for the reviewed date.
- Reading column `max-width: var(--reading)` (70ch); line height from the base rule; no justified text.
- Every external link states its destination and that it leaves the site (hidden text from `ExternalLink`).
- Index and home links are distinguishable out of context (title in the link, or hidden title text).
- The notice is ordinary text (not `role="alert"`), placed before the article text so it is read first.
- Print stylesheet keeps the notice and the sources with their addresses.
- Axe at 1280 and 375, 320 px reflow and 200 % text on one guide page.

## 8. Tests to add

`tests/BeautifulDay.Tests`:

1. `GuideTextTests`: `ParseSources` (label with a pipe in it, blank lines, missing address, extra spaces) and round trip; `ReviewedLabel`; each `Problems()` message.
2. Seed: six `guide-*` pages exist, all unpublished; every guide has title, summary, body, author and at least two sources; `.reviewed` blank; reseeding changes nothing; an edited body survives.
3. **Content rules over the seed** (review recorded in the slice report as well): for every seeded guide body, summary and title: `CopyRules.Find` is empty; no `%`; no `$` followed by a digit; no digit sequence of four or more except within "June 1" / "November 30" style dates (assert: no run of 3+ digits at all); none of "guarantee", "never floods", "will not flood", "safest", "best school", "ranked", "rating"; every guide's `guide.notice` is rendered on its page.
4. Fresh database (I): rule 1 of section 4 in full, including that no seeded guide title appears in any public page's HTML and the dead-link sweep stays green.
5. Publish rules (I): `Published` alone leaves the guide 404; adding a reviewed date and addresses on every source makes it 200; removing one address returns it to 404.
6. Public guide page (I): `h1` title; meta line "By Beautiful Day Realty · Reviewed {Month yyyy}" with `time[datetime]`; the notice; `h2` "What to know"; body `h3`s; sources as external links each with the hidden destination text; related guides list only public ones and not the current one; closing band → `/contact`.
7. Index and home (I): `/guides` lists only public guides as `li.tile--text`; home section 7 shows at most three links in catalog order and "All guides" only when more than three are public; "Read Our Guides" appears on `/buy`, a community page and `/thanks/contact` once a guide is public; footer "Guides"; header "Explore" → `/guides` only when no community is public.
8. Meta description rule 3.
9. Admin (I): index statuses; draft saves with gaps; publishing with a missing date, a missing source address or a banned phrase is refused with the reasons and keeps the typed values; a `%` in the body is refused; preview renders a draft and requires sign-in; `guide-*` hidden from the generic lists; guard test covers the three new admin pages.
10. `GuardTests`: `site.css` print block contains the `.guide__sources a::after` rule; no `http://` link in any seeded source.

`tests/BeautifulDay.A11y`: with one guide published in the test database, add `/guides` and that guide to `PublicRoutes` and reflow routes; a print-media test (`page.EmulateMediaAsync(Media = Print)`) asserting the header navigation, related list and closing band are not visible and the source addresses are; admin sweep adds `/admin/guides`, an edit page and a preview page; evidence shots of `/guides` and one guide at 1440 and 390.

## 9. Seed copy (verbatim)

Summaries are the spec's. Bodies use only the `SafeText` marks. Sources: `Label | candidate address`.

### 9.1 `flood-zones-insurance`

- Title: Flood zones and insurance in South Louisiana
- Summary: Understand flood maps and insurance questions before buying.
- Sources:
  - FEMA Flood Map Service Center | https://msc.fema.gov/portal/home
  - FloodSmart, the National Flood Insurance Program | https://www.floodsmart.gov/
  - Louisiana Department of Insurance | https://www.ldi.la.gov/

```text
Much of South Louisiana is low and close to water, so flood risk is part of almost every home search here. These are the questions worth asking early, before you make an offer.

## Look up the address
FEMA publishes flood maps through its Flood Map Service Center. Search by street address to see the flood zone shown for the property and the date of the map. Maps are revised from time to time, so check the current one instead of relying on an old listing or a neighbor's memory.

## Ask about the property itself
- Is there an elevation certificate, and what does it show?
- Has the property flooded before, and were any insurance claims made?
- Is the home raised, and how does its floor height compare with the mapped flood elevation?
- How does water drain from the lot and from the street?

## Get quotes before you commit
Flood damage is generally not covered by a standard homeowners policy; flood insurance is usually a separate policy. Ask a licensed insurance agent for flood and homeowners quotes for the specific property while you still have time to change your mind. Cost depends on the individual property, so a quote for one address tells you little about another.

## Talk to your lender
Lenders often require flood insurance for homes in certain mapped zones. Ask your lender what it will require for the specific address.

## Low risk is not no risk
A zone shown as lower risk on a map does not mean a property cannot flood. Heavy rain and storm surge can affect areas outside the highest-risk zones.
```

### 9.2 `hurricane-preparedness`

- Title: Preparing your home for hurricane season
- Summary: Plan ahead for storm season and protect important records.
- Sources:
  - Get a Game Plan, Louisiana Governor's Office of Homeland Security and Emergency Preparedness | https://www.getagameplan.org/
  - National Hurricane Center | https://www.nhc.noaa.gov/
  - Terrebonne Parish Office of Homeland Security and Emergency Preparedness | https://www.tohsep.com/
  - Lafourche Parish Government | https://www.lafourchegov.org/

```text
The Atlantic hurricane season runs from June 1 through November 30 each year. A little preparation before the season starts makes storm days less stressful, whether you already own a home here or are about to buy one.

## Know your plan
- Learn your evacuation route and decide where you would go.
- Sign up for alerts from your parish's emergency management office.
- Follow official instructions during an emergency. They take priority over anything in this guide.

## Gather supplies and documents
- Keep water, food, medications, batteries and other essentials on hand, following the checklists the state publishes.
- Store copies of insurance policies, property records, identification and a home inventory somewhere safe and easy to reach, such as a waterproof container or secure online storage.
- Take dated photographs of your home and belongings before the season begins.

## Look at the house
- Ask a qualified professional about the condition of the roof.
- Find out whether the home has shutters or other window protection, and check that they work.
- Trim trees and secure loose outdoor items before a storm approaches.

## Review your insurance
Read your policies before a storm is in the forecast. Ask your insurance agent how your deductible works for hurricane or named-storm damage, which may differ from your standard deductible, and whether you have flood coverage, which is usually a separate policy. Insurers may limit new or changed coverage when a storm is approaching, so do not wait.

## If you are buying
Ask about the age of the roof and about past storm damage and repairs, and get insurance quotes for the specific address before you commit.
```

### 9.3 `waterfront-living`

- Title: What to know about bayou and waterfront living
- Summary: Explore the practical considerations of owning waterfront property.
- Sources:
  - Terrebonne Parish Consolidated Government | https://www.tpcg.org/
  - Lafourche Parish Government | https://www.lafourchegov.org/
  - FEMA Flood Map Service Center | https://msc.fema.gov/portal/home
  - U.S. Army Corps of Engineers, New Orleans District | https://www.mvn.usace.army.mil/

```text
Living on a bayou or canal is one of the pleasures of South Louisiana. Waterfront property also raises questions that an inland home does not. Ask them before you buy.

## The water's edge
- Is there a bulkhead or other shoreline protection? How old is it, and what condition is it in? Repairs can be a significant expense.
- Who is responsible for maintaining it?
- Are there docks, boat lifts or boat sheds, and were they built with permits?

## Access
- Is the waterway navigable for the kind of boat you have in mind? Ask about depth, bridges and other restrictions.
- Is access to the water owned, shared or by agreement? Have your title professional confirm what the records show.

## Elevation, drainage and insurance
- Ask for an elevation certificate and the property's flood history.
- Look at how the lot drains.
- Get flood, wind and homeowners insurance quotes for the specific address before you commit.

## Permits and rules
Work at or near the water, such as building a dock or repairing a bulkhead, may need permits from the parish and from state or federal agencies. Check with the parish permitting office before planning any work, and ask whether existing structures were permitted.

## Inspections and upkeep
Hire inspectors who know waterfront construction. Moisture, salt air and soil movement can mean more maintenance than an inland home needs.
```

### 9.4 `schools`

- Title: Finding school information in Terrebonne and Lafourche
- Summary: Find official school information and verify attendance boundaries.
- Sources:
  - Terrebonne Parish School District | https://www.tpsd.org/
  - Lafourche Parish School District | https://www.mylpsd.com/
  - Louisiana Department of Education | https://doe.louisiana.gov/

```text
School information changes, and the right source is always the school district itself. This guide points you to official resources. It does not rate or compare schools.

## Start with the district
Terrebonne Parish and Lafourche Parish each have a public school district that publishes a directory of its schools, enrollment information and contacts. Private and parochial schools publish their own admissions information.

## Confirm the school for a specific address
School assignment depends on the address. Before you rely on a property being zoned for a particular school, confirm it directly with the district. Do not rely on a listing description, a map on another website or what a previous owner remembers. Attendance boundaries can change.

## Questions to ask the district
- Which schools serve this address at each grade level?
- How does enrollment work, and what documents are required?
- Is bus transportation available for this address?
- Are there programs or transfer options, and how do families apply?

## State resources
The Louisiana Department of Education publishes information about schools and districts statewide, including enrollment and early childhood resources.

## What we can tell you
We do not rate or rank schools. We are glad to point you to official sources so you can decide what is right for your household.
```

### 9.5 `jobs`

- Title: Working in South Louisiana
- Summary: Explore local employment resources and commute considerations.
- Sources:
  - Louisiana Workforce Commission | https://www.laworks.net/
  - Terrebonne Parish Consolidated Government | https://www.tpcg.org/
  - Lafourche Parish Government | https://www.lafourchegov.org/

```text
If you are moving to the Houma and Thibodaux area for work, or hoping to find work once you arrive, a little research helps you choose where to live.

## Who hires here
Employers in the region include marine and offshore services, energy, shipbuilding and fabrication, seafood, healthcare, education and local government, alongside retail and services. This is a general picture, not a list of openings. Hiring changes with the economy.

## Where to look
- The Louisiana Workforce Commission runs the state's official job board and career services.
- Employers post openings on their own career pages. Hospitals, school districts, colleges and parish governments list positions directly.
- Confirm any opening, schedule and pay with the employer. Do not rely on a third-party listing.

## Think about the commute
- Drive the route at the time you would actually travel before you choose a home.
- Ask about shift schedules. Offshore and marine jobs often work rotating schedules, which changes how much the daily commute matters.
- Check for bridges, school zones and anything else on your route that can add time.
- Routes can close during severe weather, so know an alternative.

## Tell us what matters
Let us know where you will be working and what kind of commute you want. We can help you look at areas that fit.
```

### 9.6 `culture-food`

- Title: Discover South Louisiana food, culture and festivals
- Summary: Explore the traditions and local experiences that make South Louisiana distinctive.
- Sources:
  - Explore Houma, Houma Area Convention and Visitors Bureau | https://www.explorehouma.com/
  - Louisiana's Cajun Bayou, Lafourche Parish tourism | https://www.lacajunbayou.com/

```text
People who move here often say the same thing: the food, the music and the calendar of festivals make it easy to feel at home.

## Food
Cajun cooking is at the center of local life: gumbo, jambalaya, étouffée, boiled crawfish in season and fresh Gulf seafood. You will find it at family tables, neighborhood restaurants and community fundraisers alike.

## Water and wildlife
Bayous, swamps and marshes surround the area. Swamp tours, fishing, boating and birdwatching are everyday pastimes, and local guides and outfitters can help you get started.

## History and museums
Local museums and historic sites tell the story of the region's Cajun heritage, its waterways and its seafood and sugar industries. Check each site's own page for opening hours before you visit.

## Festivals and Mardi Gras
Carnival season brings parades to communities across the region, and festivals celebrating food, music and local heritage run through the year. Dates and routes change from year to year, so confirm them on the organizer's or tourism office's calendar.

## Plan a visit
The parish tourism offices publish event calendars and visitor guides. If you are considering a move, come for a weekend, eat well and see which community feels like home.
```

### 9.7 Checking the candidate addresses

During the slice, request each candidate address once (a plain GET; this is a lookup, not a download). Keep an address only when it answers over `https` (directly or after redirects that stay on the same organization's site) and the page is clearly the named organization's. If an address redirects to a new official address, seed the new one. If it fails, or you cannot tell, **seed the label with a blank address** and list it in the slice report. Do not search for or substitute any non-official site. If you have no network access, seed the candidates as written and say in the report that none was checked. Either way the guides stay drafts and the owner opens every link before publishing.

## 10. Implementation order

1. `Guides.cs` (`GuideCatalog`, `Guide`, `GuideSource`, `GuideText`), snapshot additions, `LiveRoutes`. Test 1.
2. Check the source addresses (9.7); seed page rows and `content.json` keys with the copy of section 9. Tests 2, 3.
3. `Guides.razor`, `GuidePage.razor`, CSS and print rules. Tests 4, 5, 6, 8, 10.
4. `Home.razor` section 7. Test 7 and the existing home tests.
5. `CopyRules` additions; admin index, editor, preview; generic-screen filters; dashboard panel. Test 9.
6. Accessibility, print and evidence tests.
7. Docs: `BROKERAGE_SITE_DESIGN.md` section 4 (`Guide`, `GuideSource` replaced by this file), `PHOTO_CREDITS.md` (G1–G6 "not used"). Slice report, including the content-rules review (test 3) and the result of 9.7 per address.

## 11. Release notes for the owner

- **Database:** no change. Nothing to import for this slice.
- **Nothing about guides is public after this release.** Six draft guides are waiting under admin, Guides.
- **To publish a guide:** open it, read the Preview, correct anything that is not right for this area, open every source link and fix or remove any that is wrong, set "Reviewed on" to the day you checked it, tick Published, save. The page, the "Guides" footer link, the home page list and the "Read Our Guides" links appear by themselves. Publish them one at a time; the spec suggests flood and waterfront first.
- **What the drafts are:** general checklists and pointers to official sources. They contain no prices, premiums, percentages, rankings or promises, and every guide page carries a notice that it is not legal, insurance, financial or engineering advice. They were written by the site's architect, not by a licensed professional; **your review is the approval.**
- **Review again** at least once a year and when rules change (flood and insurance especially); update the reviewed date when you do.
- The author line reads "By Beautiful Day Realty". Change it per guide if a named person should be credited.
- The newsletter sign-up that the original spec placed on the guides page is not built (deferred).
