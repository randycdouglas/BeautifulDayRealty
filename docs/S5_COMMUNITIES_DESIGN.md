# S5 design: communities

Written 2026-12-08 by the architect for a Sonnet implementer. Built **after S6**. Read `ARCHITECTURE.md`, `BROKERAGE_SITE_DESIGN.md` (BD), the handoff spec section 6 (`/communities*`), `V3_IMPLEMENTATION_PLAN.md` (sections 2, 3.2, 3.3, 3.6, 4) and `PHOTO_CREDITS.md`. **Where this file and BD, `BUILD_SLICES.md` or the V1/V3 amendments disagree, this file wins.** American English throughout.

## 1. What S5 delivers

- `/communities` and `/communities/{slug}` for Houma, Bayou Cane, Thibodaux and West End.
- Home section 6 (the ink "Life along the bayou" band).
- "Explore" in the header, "Communities" in the footer, and the "Explore Communities" links on `/relocate` and agent profiles come alive by the existing `LiveRoutes` rules.
- Admin: a Communities screen (text, photographs, publish).
- **No migration.** Communities are stored in the existing `SitePages` and `ContentBlocks` tables.

## 2. Decisions

| # | Decision | Why |
| --- | --- | --- |
| C-1 | **Text-first launch.** Community pages need no photograph. A page with no photograph uses the text intro (hero variant 3); lists and the home band show text entries with a top rule instead of photo tiles. No box, tint, icon or generic photograph ever stands in | There is no verified local photography. The V3 brief bans empty photo boxes and mislabeled places; a text layout breaks neither rule, and it gives the header its "Explore" item and the dead "Explore Communities" links a target |
| C-2 | **Houma, Bayou Cane and Thibodaux are seeded published; West End is seeded unpublished.** Each can be switched off or on in admin | The owner authorized building and publishing without further confirmation and delegated the text-first-or-hidden choice. The three seeded texts are the handoff's approved copy and state only general, checkable facts about places. West End's meaning is unconfirmed (BD Q3). The site is still closed to search engines (`Site:LaunchApproved` false), so this is a review launch. **This replaces "seeded unpublished" in BD section 2 and `BUILD_SLICES.md` S5.** To ship them hidden instead, change three `true` values in the seed (section 3.3); nothing else changes |
| C-3 | No `Area` table. A community is one `SitePage` row (`community-{slug}`) plus `ContentBlock` rows (`community-{slug}.*`), read through a typed `Community` record. The set of communities is fixed in code (`CommunityCatalog`) | Owner constraint: no schema change where a reasonable design avoids one. The spec's sitemap fixes the four communities; adding a fifth is a small release, not an admin action |
| C-4 | Photographs are optional and admin-chosen. A photograph on a place-named page must have a recorded source (`Media.Source` not `Unknown`), and the editor makes the admin confirm that it was taken in that place every time a photograph is saved on the page | "Do not label generic photos as specific towns" |
| C-5 | Home band: **photo mode** exactly as V3 (Houma, Thibodaux, "Bayou living") only when all three photographs exist; otherwise **text mode** listing the published communities. Never a mix | Consistent row; no half-empty grid |
| C-6 | The V1 rule "a community cannot be published without an image" and the `photos-2`/C1–C4 stock download are withdrawn. Nothing is downloaded in this slice | Follows C-1 |
| C-7 | No search link in this slice (S8 adds "Search {Name} homes"). No JSON-LD in this slice (S10 adds breadcrumbs site-wide) | Keeps slices separate |

## 3. Data (no migration)

### 3.1 Storage

| What | Where |
| --- | --- |
| Existence, title, meta description, hero photograph, card photograph, published flag | `SitePage` with `Key = "community-{slug}"` (`Title`, `MetaDescription`, `HeroMediaId`, `CardMediaId`, `Published`) |
| Name | block `community-{slug}.name` |
| Hero headline (`h1`) | block `community-{slug}.1.headline` |
| Hero line | block `community-{slug}.1.body` |
| Optional extra text about the place | block `community-{slug}.2.body` (not seeded; created by the editor when filled) |
| Search query (S8) | block `community-{slug}.search` (not in S5) |
| Region photograph for the home band tile "Bayou living" | `SitePage` `communities`, column `CardMediaId` |

Keys fit the existing limits (`SitePage.Key` 50, `ContentBlock.Key` 100).

### 3.2 `Common/Communities.cs`

```csharp
public static class CommunityCatalog
{
    /// The communities this build knows, in display order. Slugs are the spec's and never change.
    public static readonly IReadOnlyList<string> Slugs = ["houma", "bayou-cane", "thibodaux", "west-end"];
    /// The two communities shown as photo tiles on the home page (V3).
    public static readonly IReadOnlyList<string> HomeFeatured = ["houma", "thibodaux"];
    public static string PageKey(string slug) => "community-" + slug;
    public static bool IsKnown(string slug);
}

public sealed record Community(string Slug, string Name, string? Headline, string? HeroLine, string? Body, SitePage Page)
{
    public string Path => "/communities/" + Slug;
    /// The one rule every reader uses.
    public bool IsPublic => Page.Published && Name.Length > 0 && !string.IsNullOrWhiteSpace(Headline);
    public Media? CardPhoto => PlacePhotoOk(Page.CardMedia) ? Page.CardMedia : PlacePhotoOk(Page.HeroMedia) ? Page.HeroMedia : null;
    public Media? HeroPhoto => PlacePhotoOk(Page.HeroMedia) ? Page.HeroMedia : null;
    public static bool PlacePhotoOk(Media? m) => m is not null && m.Source != MediaSource.Unknown && (m.IsDecorative || !string.IsNullOrWhiteSpace(m.Alt));
}
```

`SiteSnapshot` gains (built once in its constructor from the pages and blocks it already holds):

- `IReadOnlyList<Community> Communities`: one per catalog slug whose `SitePage` exists, in catalog order.
- `IReadOnlyList<Community> PublicCommunities`: those with `IsPublic`.
- `Community? PublicCommunity(string slug)`.

A photograph that fails `PlacePhotoOk` is simply not shown (the page falls back to text); it never blocks the page.

### 3.3 Seed

`Seeder.Pages` gains a `Published` value per entry (existing entries stay `true`) and four rows, inserted when the key is missing, never updated:

| Key | Title | Meta description | Published |
| --- | --- | --- | --- |
| `community-houma` | Houma Real Estate & Community Guide \| Beautiful Day Realty | Explore Houma, Louisiana, with practical homebuying and relocation guidance from Beautiful Day Realty. | **true** |
| `community-bayou-cane` | Bayou Cane Real Estate & Community Guide \| Beautiful Day Realty | Explore Bayou Cane, Louisiana, with practical homebuying and relocation guidance from Beautiful Day Realty. | **true** |
| `community-thibodaux` | Thibodaux Real Estate & Community Guide \| Beautiful Day Realty | Explore Thibodaux, Louisiana, with practical homebuying and relocation guidance from Beautiful Day Realty. | **true** |
| `community-west-end` | West End Real Estate & Community Guide \| Beautiful Day Realty | Explore the West End area with practical homebuying and relocation guidance from Beautiful Day Realty. | false |

(The West End description drops the spec's "West End, Louisiana": West End is not a municipality and its meaning is unconfirmed.)

New keys in `content.json`:

| Key | Text |
| --- | --- |
| `communities.1.headline` | Find your place\nin South Louisiana. |
| `communities.1.body` | Explore local communities and practical considerations for your next move. |
| `communities.2.headline` | Get to know the area |
| `communities.3.headline` | Not sure where to start? |
| `communities.3.body` | Tell us what matters to you, from commute to property features. |
| `community.2.headline` | What to consider before moving |
| `community.2.body` | Check travel routes, school attendance boundaries, flood maps, insurance quotes and property-specific utilities. Conditions vary by address. |
| `community.3.headline` | Explore with local guidance. |
| `community.3.body` | Tell us about the property and location you have in mind. |
| `community-houma.name` | Houma |
| `community-houma.1.headline` | Life in Houma |
| `community-houma.1.body` | Explore the parish seat of Terrebonne Parish, its downtown, waterways and residential areas. |
| `community-bayou-cane.name` | Bayou Cane |
| `community-bayou-cane.1.headline` | Life in Bayou Cane |
| `community-bayou-cane.1.body` | Explore this community near Houma and consider access to daily services and travel routes. |
| `community-thibodaux.name` | Thibodaux |
| `community-thibodaux.1.headline` | Life in Thibodaux |
| `community-thibodaux.1.body` | Discover the Lafourche Parish community known for its historic downtown and Nicholls State University. |
| `community-west-end.name` | West End |
| `community-west-end.1.headline` | Life in West End |
| `community-west-end.1.body` | Explore the West End area with local guidance. |
| `home.6.link` | Explore all communities |
| `home.6.region.title` | Bayou living |
| `home.6.region.link` | Explore the region |

All of it is the spec's copy (section 6), with the West End hero line as corrected in `DESIGN_DECISIONS.md`. The spec's `communities.2` body ("Explore Houma, Bayou Cane, Thibodaux and West End.") is **not** seeded, because it would name an unpublished community. No update set is needed (no existing text changes).

## 4. Routes and visibility

`LiveRoutes`:

- Add `communities` to `Implemented`. It is live when its `SitePage` is published **and** `PublicCommunities.Count > 0`.
- A key that starts with `communities/` is live when `PublicCommunity(rest)` is not null (same shape as the `our-team/` rule). `KeyForHref("/communities/houma")` already yields `communities/houma`.

Consequences, with no further code: header "Explore" → `/communities` (already coded in `SiteNavItems.HeaderAsync`); footer Company "Communities"; `ResourceLinks` on `/relocate` and the `Cta` on agent profiles show "Explore Communities".

Rules (each tested):

1. An unpublished or unknown community answers 404 and is linked nowhere; its name appears on no public page, in no meta description and (S10) in no sitemap.
2. With no community published, `/communities` is 404, "Explore" is absent (unless S7's guides are live), and the home band is absent.
3. `/communities` meta description: the stored description unless it names a community that is not public; then "Discover {names} and nearby South Louisiana communities." built from the public names with `TeamText.JoinNames` (same approach as `TeamText.OurTeamDescription`; put it in `Communities.cs` as `CommunityText.IndexDescription(snap)`). The seeded description names West End, so the computed one is what ships.
4. A photograph renders only when `PlacePhotoOk`; otherwise the text layout. Never a placeholder.
5. Slugs never change; the name is editable and the URL does not follow it.

## 5. Components and pages

### 5.1 `Components/Shared/TextTile.razor` (new)

The text counterpart of `ImageTile`, for lists that have no photographs:

```html
<li class="tile tile--text">
  <h3>Houma</h3>
  <p class="tile__text">Explore the parish seat of Terrebonne Parish, …</p>
  <a class="tile__link" href="/communities/houma">Explore Houma<span aria-hidden="true">&nbsp;→</span></a>
</li>
```

Parameters: `Title`, `Text`, `LinkLabel`, `Href`, `HiddenLinkText`. CSS (new, tokens only): `.tile--text { border-top: 1px solid var(--rule-strong); padding-top: 18px; }` and `.tile--text h3 { margin-top: 0; }`. It sits in the existing `TileGrid` (`ul.tile-grid`, three columns from 651 px). On the ink band the rule, heading and link inherit the band's colors; check the link's contrast and focus ring with axe (ivory on ink is 14:1).

### 5.2 `Components/Shared/CommunityTile.razor` (new)

Given a `Community` and `bool Photos`: renders `ImageTile` (`Ratio="4/3"`, `Media = MediaImage.From(c.CardPhoto)`) when `Photos` is true, otherwise `TextTile`. Title = name, text = hero line, link label "Explore {Name}", href = path.

### 5.3 `/communities` (`Pages/Communities.razor`, `LivePageBase`, key `communities`)

1. `<PageHead PageKey="communities" Description="@description" />`, `Breadcrumbs` ("Communities").
2. `Hero` with `HeroImage` (variant 2 when the `communities` page has a hero photograph, else text): headline `communities.1.headline`, body `communities.1.body`, `EmphasiseLastLine`.
3. `section.section > .container`: `<h2>` `communities.2.headline`; `TileGrid` of `CommunityTile` for every public community, with `Photos = PublicCommunities.All(c => c.CardPhoto is not null)`.
4. `ClosingBand`: `communities.3.headline`, `communities.3.body`, `<Cta Href="/contact">Contact Us</Cta>`.

### 5.4 `/communities/{slug}` (`Pages/CommunityPage.razor`)

Pattern of `AgentProfile.razor` (not `LivePageBase`): load the snapshot, `PublicCommunity(Slug)`, `Navigation.NotFound()` when null.

1. `<PageHead PageKey="@CommunityCatalog.PageKey(Slug)" />` (title and description come from the row), `Breadcrumbs` ("Communities" → `/communities`, then the name).
2. `Hero`: `Image` from `HeroPhoto` (variant 2, compact photographic intro) or none (text intro); headline `.1.headline`; body `.1.body`. No actions in S5 (S8 adds the search button here).
3. `ContentSection Surface="linen"`: headline `community.2.headline`, body `community.2.body`; when `community-{slug}.2.body` is filled, a second `RichText` under it; actions `<Cta Href="/guides">Read Our Guides</Cta>` (renders only once S7 has a published guide).
4. `ClosingBand`: `community.3.headline`, `community.3.body`, `<Cta Href="/contact">Contact Us</Cta>`.

One `h1` (the hero), `h2`s in order.

### 5.5 Home section 6 (`Pages/Home.razor`)

Replaces the `Drafts.Enabled` stub for `home.6`. Renders when `Snap.PublicCommunities.Count > 0`:

```html
<section class="section surface-ink">
  <div class="container">
    <SectionIntro Eyebrow="home.6.eyebrow" Headline="home.6.headline" />
    <TileGrid> … </TileGrid>
    <p class="section-more"><a class="tile__link" href="/communities">{home.6.link} →</a></p>   <!-- text mode only -->
  </div>
</section>
```

- **Photo mode** when both `HomeFeatured` communities are public with a `CardPhoto` **and** the `communities` page has a `CardMedia` that passes `PlacePhotoOk`: three `ImageTile`s at 4/3: Houma, Thibodaux, and the region tile (title `home.6.region.title`, link `home.6.region.link` → `/communities`, photograph = the region photograph). No trailing link.
- **Text mode** otherwise: one `TextTile` per public community (catalog order), then the trailing link.
- With nothing published and `Drafts.Enabled`, keep the existing text draft.

Section order on home stays: hero, trust, services, story, agents, **communities**, guides (S7), closing.

## 6. Admin

`AdminLayout.Links`: add `("/admin/communities", "Communities")` after Team.

### 6.1 `/admin/communities` (`CommunityIndex.razor`)

- Table: name, address (`/communities/{slug}`), status ("Public", "Hidden", or "Published but not shown: the name or headline is blank"), photographs ("hero and card", "card only", "none: text layout"), Edit link.
- Below: form "Home page: region photograph" with one select (None, then every `Media`), saved to `SitePage communities.CardMediaId`. Hint: "Shown on the home page tile 'Bayou living' when Houma and Thibodaux also have photographs. Use a regional bayou scene whose source is recorded; do not use a photograph that is already on the home page." Refuse a `Media` whose `Source` is `Unknown` ("Record where this photograph came from under Photos first.").

### 6.2 `/admin/communities/{slug}` (`CommunityEdit.razor`)

Unknown slug → not found. Reminder at the top (BD section 7): "Describe the place, not the people. No school ratings, no safety or crime claims, nothing about who lives there."

| Field (id) | Stored in | Rules |
| --- | --- | --- |
| Name (`Name`) | `.name` | Required, max 100 |
| Browser title (`Title`) | `SitePage.Title` | Required, max 200 |
| Search description (`MetaDescription`) | `SitePage.MetaDescription` | Max 500 |
| Heading (`Headline`) | `.1.headline` | Required to publish, max 200 |
| Introduction (`HeroLine`) | `.1.body` | Max 1000 |
| More about this place (`Body`) | `.2.body` | Optional, max 8000; `SafeText` marks allowed; hint lists them |
| Hero photograph (`HeroMediaId`) | `SitePage.HeroMediaId` | None or a `Media` id |
| Card photograph (`CardMediaId`) | `SitePage.CardMediaId` | None or a `Media` id; hint "With none, the hero photograph is used on cards" |
| This photograph was taken in {Name} (`PhotoLocationConfirmed`, checkbox) | not stored | **Required whenever either photograph is selected.** Error: "Confirm that the photograph was taken in {Name}, or choose none. A generic photograph must not be labeled as a specific place." |
| Published (`Published`) | `SitePage.Published` | See below |

Save rules:

- A selected photograph with `Source == Unknown`, or not decorative with blank alt, is refused with the reason and a link to its Photos page.
- `CopyRules.Find` (6.3) over Name, Heading, Introduction and Body: any hit is a blocking error naming the phrase.
- Publishing needs Name and Heading. No photograph is needed.
- Blocks are upserted (created when missing; a cleared optional field is saved as blank text, which hides it). `Content.Invalidate()`, redirect with the saved notice.
- No delete. No slug field (shown read-only).

### 6.3 `Common/CopyRules.cs` (new; reused by S7)

`public static IReadOnlyList<string> Find(string? text)`: returns the banned phrases found (case-insensitive, whole-phrase match). List for S5: "safe neighborhood", "safest", "low crime", "crime rate", "good schools", "best schools", "top-rated school", "school rating", "school ranking", "great schools", "family-friendly", "perfect for families", "exclusive neighborhood", "desirable neighborhood", "does not flood", "never flooded", "no flood risk", "won't flood". Keep the list short and exact: it is a safety net for obvious mistakes, not a reviewer. S7 adds its own entries.

### 6.4 Generic screens

- `PagesList.razor` and `ContentGroups.razor` leave out pages and groups whose key starts with `community-` (they are edited on the Communities screen). `PageEdit` still works for such a key if typed by hand; harmless.
- Dashboard "Pages switched off": leave out `community-*` rows; add a "Communities" panel: "{n} public, {m} hidden. Manage communities."
- `Dashboard` unknown-source query: unchanged (it already covers `SitePages` hero and card photographs).

## 7. Accessibility

- Text tiles are list items with a real heading and one link; the link text names the place ("Explore Houma"), so no hidden text is needed.
- Photo tiles: alt text is the `Media` alt (it must describe the scene; the editor's confirmation covers the place).
- The ink band: check eyebrow (`--eyebrow-on-dark`), heading, text, link and the 3 px focus ring with axe at 1280 and 375.
- One `h1` per page, ordered headings (existing test, extended to the new routes).
- 320 px reflow and 200 % text on `/communities` and one community page.

## 8. Tests to add

`tests/BeautifulDay.Tests`:

1. Seed: fresh database has the four `community-*` pages with the published flags of 3.3 and every block of 3.3; a second seed run changes nothing; an edited block survives; an unpublished page stays unpublished after reseeding.
2. Banned-phrase test: `CopyRules.Find` returns nothing for every seeded `community*` and `communities*` block.
3. `CommunityTests` (I): fresh database → `/communities`, `/communities/houma`, `/communities/bayou-cane`, `/communities/thibodaux` are 200; `/communities/west-end` and `/communities/nowhere` are 404; "West End" appears in no public page's HTML and in no meta description; header has "Explore" → `/communities`; footer has "Communities"; `/relocate` shows "Explore Communities".
4. Unpublish all three → `/communities` 404, no "Explore", no home band, no "Communities" in the footer, dead-link sweep still green.
5. Text mode: `/communities` has three `li.tile--text` and no `img` inside the grid; home band is `section.surface-ink` with text tiles and the "Explore all communities" link; no element with a background image; no empty `img`.
6. Photo mode (test photographs with `Source = OwnerSupplied`): community with a hero photograph renders `section.hero--photo.hero--page`; all three with card photographs → `/communities` uses `ImageTile`s; home band shows exactly Houma, Thibodaux and "Bayou living" when the region photograph is set, and falls back to text mode when it is not or when one photograph has `Source = Unknown`.
7. Section order on home with everything public: hero, trust, services, story, agents, communities, closing.
8. Admin (I): index lists four; editing saves page row and blocks; publish without a heading is refused; selecting a photograph without the confirmation is refused; an `Unknown`-source photograph is refused; a banned phrase is refused; publishing West End makes it public and adds it to the lists; the generic Content and Pages lists do not show `community-*`; guard test covers the two new admin pages.
9. Component tests: `TextTile`, `CommunityTile` in both modes.

`tests/BeautifulDay.A11y`: add `/communities` and `/communities/houma` to `PublicRoutes` and to the reflow routes; admin sweep adds `/admin/communities` and one edit page; `V3EvidenceTests` adds full-page shots of `/communities` and `/communities/houma` at 1440 and 390 and the home page with the band.

## 9. Implementation order

1. `Communities.cs` (`CommunityCatalog`, `Community`, `CommunityText`), `SiteSnapshot` additions, `LiveRoutes`. Unit tests.
2. Seeder page rows with the published flag; `content.json` keys. Tests 1, 2.
3. `TextTile`, `CommunityTile`, CSS. Test 9.
4. `Communities.razor`, `CommunityPage.razor`. Tests 3, 4, 5, 6.
5. `Home.razor` section 6. Tests 5, 6, 7 and the existing home tests.
6. `CopyRules`, admin index and editor, generic-screen filters, dashboard panel. Test 8.
7. Accessibility tests and screenshots.
8. Docs: `PHOTO_CREDITS.md` (slots C0–C4 marked "optional; owner-supplied or located stock; the site launches text-first"), `BROKERAGE_SITE_DESIGN.md` section 4 (`Area` replaced by this file). Slice report.

## 10. Release notes for the owner

- **Database:** no change. Nothing to import for this slice.
- **What appears:** "Explore" in the header; pages for Houma, Bayou Cane and Thibodaux; a "Life along the bayou" band on the home page. They are **text-only** by design until real local photographs exist. West End stays hidden until you confirm what it means locally.
- **To hide a community:** admin, Communities, untick Published. To hide all of them, untick all three; "Explore" and the home band disappear with them.
- **Photographs:** upload under Photos with the source recorded, then choose them under Communities. Use only photographs actually taken in that place; the editor asks you to confirm it. When Houma and Thibodaux have photographs and a regional bayou photograph is chosen on the Communities screen, the home band switches to photo tiles by itself.
- **Copy:** the texts are the handoff's short introductions. Longer, locally written descriptions can be added per community under "More about this place".
- Decision made on your behalf (C-2): three communities are public at first deploy. Say so if you would rather they start hidden.

## S13 amendment

The slug is now the internal id only (page key, block prefix, admin URL). The public URL segment is an editable web address (S13 A-1 to A-5) and old addresses redirect. C-5 now follows the editor's card style (S13 L-1): the default, "featured", is the behavior described above.
