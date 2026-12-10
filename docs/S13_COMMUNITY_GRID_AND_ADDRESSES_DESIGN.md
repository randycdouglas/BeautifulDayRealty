# S13: community grid layout, editable web addresses, aligned links

Design by Fable, 2026-12-10. One build pass.

## 0. Findings
- Public paths are `/communities/{slug}`; admin "Address" column prints `Community.Path`.
- A community = `SitePage` row `community-{slug}` + `ContentBlock` rows `community-{slug}.*`; set is `CommunityCatalog.Slugs` (Common/Communities.cs). Slug is both internal id and URL segment (~130 test refs, 4 golden fixtures).
- No path redirect exists; only the host 301 `UseCanonicalRedirect` (Common/SiteEndpoints.cs).
- Canonical comes from the request path (PageHead.razor); sitemap uses `community.Path`.
- Home section (Components/Pages/Home.razor ~98-126) has "featured" mode (houma + thibodaux photo tiles + region tile, only when all three photos exist) else text tiles for every public community + "Explore all communities".
- Both themes share Home.razor, TextTile.razor, TileGrid.razor; Signature overrides ImageTile (SignatureImageTile.razor adds `.body`).
- Classic guard: tests/BeautifulDay.Tests/ClassicGoldenTests.cs (`CurrentLength`, `CurrentSha256`, `MarkedBlocks` list whose removal yields S12 file; quick-links selector guards read `MarkedBlocks[0]`). **Note: `MarkedBlocks` now already has two entries (S12b quick links, S12d team portraits); the S13 block is the third.** site.css is LF; GuardTests forbid color literals outside `:root`.
- signature.css: no hash guard; every selector starts `.bdr-signature`; `ThemeUnitTests.Signature_class_contract_covers_every_class_the_site_styles` requires Signature to style every class Classic styles.
- Keys starting `community-` are excluded from generic Content/Pages admin (`CommunityCatalog.IsCommunityKey`).

## 1. Decisions
| # | Decision |
|---|---|
| A-1 | Editable web address per community. Internal id (`houma`, ...) stays forever as page key, block prefix and admin URL; only the public segment changes. No migration. |
| A-2 | Until saved, the address is made from the name ("Terrebonne Parish" → `terrebonne-parish`). Seeded names slugify to today's slugs, so fresh DB/tests/goldens don't change; production moves to parish URLs on deploy. |
| A-3 | Once saved, the address is stored and does not follow later name edits. |
| A-4 | Old addresses 301 forever, one hop, query kept. The internal id is always an old address. Hidden community's addresses → 404. |
| A-5 | An address, old address or id of one community can never be taken by another. |
| A-6 | Count stays fixed at four. |
| L-1 | Layout options: cards in a row (2/3/4) and card style (text / photos / featured). |
| L-2 | Layout = two unseeded content blocks; absent = today's behavior exactly. |
| L-3 | "Cards in a row" also applies to the `/communities` grid. |
| C-1 | Link alignment on every `.tile`, CSS only. |

## 2. Data (no migration, nothing seeded)
| Key | Value | Absent |
|---|---|---|
| `community-{id}.address` | URL segment | from name |
| `community-{id}.old-addresses` | earlier segments, one per line | none (id implied) |
| `community-home.columns` | 2/3/4 | 3 |
| `community-home.cards` | text/photos/featured | featured (featured when complete, else text) |

## 3. Code
### 3.1 Common/Communities.cs
- `CommunityCatalog`: comment fix (slugs are internal ids); `public const string HomeKey = "community-home";`.
- `Community` record: keep positional `Slug` (internal id); add `public string Address { get; init; } = "";`, `public IReadOnlyList<string> OldAddresses { get; init; } = [];`; `Path` = `"/communities/" + (Address.Length > 0 ? Address : Slug)`.
- New `static class CommunityAddresses`: `MaxLength = 60`; `Slugify(string?)`: trim, lowercase invariant, strip leading `/communities/` or `/` and a trailing `/`, FormD and drop combining marks, drop apostrophes and periods, other runs of non `[a-z0-9]` → one hyphen, trim hyphens, cut to 60, trim hyphens. "St. Mary Parish" → `st-mary-parish`.
- `Resolve(IReadOnlyList<string> ids, Func<string,string?> block)` → dictionary id → (Address, Old). Pure, catalog order: (1) current = first valid of Slugify(stored .address), Slugify(.name), id; valid = non-empty, not another community's id, not an earlier community's current address. (2) old = stored `.old-addresses` lines slugified non-empty + id, distinct, minus own current, minus any other's current or id. (3) An old address claimed by two: earlier in catalog keeps it.
- `sealed record CommunityLayout(int Columns, string Cards)`: `ColumnsKey`, `CardsKey`, `Text="text"`, `Photos="photos"`, `Featured="featured"`, `ColumnChoices=[2,3,4]`, `Read(SiteSnapshot)` (invalid/missing → 3, Featured), `GridClass => Columns switch { 2 => "tile-grid--2", 4 => "tile-grid--4", _ => null }`.
- `CommunityAdmin.HomeCardsNote(SiteSnapshot)`: names public communities without a card photo.

### 3.2 Data/SiteContent.cs
- In `Communities` initializer call `Resolve` once and set `Address`, `OldAddresses`.
- Keep `PublicCommunity(slug)` (by id). Add `PublicCommunityAt(string address)` (ordinal on Address among public) and `MovedCommunity(string segment)` (public community whose OldAddresses contains it).

### 3.3 URL consumers
- CommunityPage.razor: `community = Snap.PublicCommunityAt(Slug)`; `PageHead PageKey="@CommunityCatalog.PageKey(community.Slug)"`.
- Common/LiveRoutes.cs: `communities/` branch uses `PublicCommunityAt`.
- Seo/SiteMap.cs ~58: `IsLiveAsync("communities/" + community.Address)`.

### 3.4 Redirect middleware
`UseCommunityRedirects` in SiteEndpoints.cs: GET/HEAD, path starts `/communities/` (ignore case), remainder after trimming one trailing `/` is one non-empty segment; read snapshot (`SiteContent.GetAsync()`); if `PublicCommunityAt(seg)` null and `MovedCommunity(seg)` is target → 301, `Location = PathBase + target.Path + QueryString`. Else next. Register in Program.cs right after `app.UseAdminPathRules(config);`; update the order comment.

### 3.5 Home and index
Home.razor: `layout = CommunityLayout.Read(Snap)`; compute featured/regionPhoto as now only when `layout.Cards == Featured` else `regionPhoto = null`; `communityPhotos = layout.Cards == Photos && Snap.PublicCommunities.All(c => c.CardPhoto is not null)`; `communityGridClass = regionPhoto is not null ? null : layout.GridClass`. Markup: `<TileGrid Class="@communityGridClass">`, `<CommunityTile Community="community" Photos="communityPhotos" />` in the non-featured branch (create/adjust CommunityTile so photo mode shows the card photo above name, text mode today's TextTile). "Explore all communities" rule unchanged. Hide-empty rules unchanged. Communities.razor: `<TileGrid Class="@CommunityLayout.Read(Snap).GridClass">`. Default 3 emits no class (byte-identical HTML).

### 3.6 Admin CommunityIndex.razor
- Lede: "There are four communities. Each can be renamed, shown or hidden, and each can have photographs. Without a photograph a community is shown as text."
- Header "Address" → "Web address" (column order unchanged).
- Replace the region-photo form with `<h2>Home page: communities section</h2>`, keep `@formname="community-region"`; missing Columns/Cards in a post = keep stored value.
- `Columns` select "Cards in a row" (2,3,4), hint "On a wide screen. Phones always show one card per row. Also used on the Communities page."
- `Cards` select "Card style": text "Text cards: name, introduction and link"; photos "Photo cards: each community's card photograph above its name"; featured "Two photo cards and the region photograph". Hint: "Photo cards are used only when every community shown has a card photograph; until then the cards are text. The third style shows {name of houma} and {name of thibodaux} and the region photograph below, three in a row." (real names). Never saved: preselect featured if region photo set else text. When photos selected and some missing: `<p class="notice">No card photograph yet: {names}. The home page shows text cards until each has one.</p>`.
- RegionMediaId hint: "Used only by the style 'Two photo cards and the region photograph'. Use a regional scene whose source is recorded; do not use a photograph that is already on the home page."
- Button "Save home page section". Errors "Choose 2, 3 or 4." / "Choose one of the card styles." Save upserts both blocks, sets `page.CardMediaId`, `Content.Invalidate()`, `RedirectSaved`.

### 3.7 Admin CommunityEdit.razor
Replace the read-only address paragraph with `<Field Id="Address" Label="Web address" ... MaxLength="60">`, hint: "The last part of the page's address: beautifuldayrealty.com/communities/**{address}**. Use lowercase letters, numbers and hyphens. Leave blank to make it from the name. If you change it, the old address keeps working and sends visitors to the new one." When old addresses exist: `<p class="field__hint">Old addresses that still lead here: /communities/houma, ...</p>`. Load = resolved current address.
Save: wanted = Slugify(Address) or Slugify(name); errors: empty → "Enter a web address using letters or numbers, for example terrebonne-parish."; typed > 60 → "The web address must be 60 characters or fewer."; equals another's current/old/id → "Another community uses or used the address /communities/{wanted}. Choose a different one." If wanted != current: add current to old, remove wanted from old, write `.old-addresses` (newline, distinct), mark page row Modified (sitemap lastmod). Always write `.address = wanted`. Admin URLs stay by id. Add "View on the site" link if other editors have that pattern (see GuideEdit.razor).
ContentGroups.razor lines ~58, 65: neutral wording ("The page listing the communities...", "...every community page.").

## 4. CSS
### Classic site.css: new marked block, LF, directly after the two `.tile-grid--services` media lines and before `.rental-line`:
```css
/* Community grid (S13): begin. Owner-approved: cards per row, and each card's link sits on the bottom edge of its row. */
.tile { display: flex; flex-direction: column; }
.tile__media { flex: none; }
.tile__link { margin-top: auto; align-self: flex-start; }
@media (min-width: 40.6875rem) { .tile-grid--2, .tile-grid--4 { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
@media (min-width: 64rem) { .tile-grid--4 { grid-template-columns: repeat(4, minmax(0, 1fr)); } }
/* Community grid (S13): end. */
```
### Signature signature.css (in place)
- `.bdr-signature .tile`: `display: flex; flex-direction: column;` (was block).
- `.bdr-signature .photo`: add `flex: none;`.
- `.bdr-signature .tile .body { padding: 26px; display: flex; flex-direction: column; flex: 1 1 auto; }`.
- `.bdr-signature .tile__link`: add `margin-top: auto; align-self: flex-start;`.
- In `@media (min-width: 761px)` after the 3-col rule: `.bdr-signature .tile-grid--2, .bdr-signature .tile-grid--4 { grid-template-columns: repeat(2, minmax(0, 1fr)); }`; in `@media (min-width: 1024px)`: `.bdr-signature .tile-grid--4 { grid-template-columns: repeat(4, minmax(0, 1fr)); }`.

## 5. Guards and goldens
- Golden HTML fixtures must NOT change; do not run `BDR_UPDATE_GOLDEN=1`. A golden failure is a bug.
- ClassicGoldenTests: add `("/* Community grid (S13): begin.", "/* Community grid (S13): end. */")` to `MarkedBlocks`; recompute `CurrentLength`/`CurrentSha256` from disk bytes (LF); update comment; add guard `Every_selector_in_the_community_grid_block_starts_with_tile` (same shape as the quick-links guard, using this block's index).

## 6. Tests
Update CommunityAdminTests (region form still posts; lede/"never changes" assertions). Add:
- Unit: Slugify theory ("Terrebonne Parish"→`terrebonne-parish`, "St. Mary Parish"→`st-mary-parish`, " /communities/Houma/ "→`houma`, "Côte Blanche"→`cote-blanche`, "!!!"→"", 80 chars → ≤60 no trailing hyphen). Resolve cases (seeded → ids with empty old; renamed no stored address → slug of name with id old; stored wins; duplicate names → second falls back to id; stored equal to another's id ignored; old never contains any current). CommunityLayout.Read cases and GridClass.
- Integration (no auto-redirect client): rename houma to "Terrebonne Parish" → `/communities/terrebonne-parish` 200 with canonical; `/communities/houma?x=1` 301 to `/communities/terrebonne-parish?x=1`; sitemap new not old; home and index links new. a→b→c: a and b go straight to c. Hidden: 404. Layout: columns 2/4 classes on home and index; 3/garbage plain; photos complete → img tiles + "Explore all"; photos incomplete → all text; text with region set → text; absent → existing photo-mode test passes.
- Admin: Address "Terrebonne Parish" stores `terrebonne-parish` and records `houma`; blank uses name; another's address or id (`thibodaux`) refused, nothing saved; home section saves both blocks; bad value refused; /admin/content and /admin/pages show no `community-` rows.
- CSS guards: both sheets style `tile-grid--2`/`--4`; both have `.tile__link` with `margin-top: auto`.
- Browser (tests/BeautifulDay.A11y), both themes, 1280 px: on `/` with four communities of different intro lengths, `.tile__link` bottoms in a row equal within 1 px.

## 7. Docs
Amend S5_COMMUNITIES_DESIGN.md (slug rule, C-5), DESIGN_DECISIONS.md (A-1..A-6, L-1..L-3, C-1), S12_THEMES_DESIGN.md T-3 (marked blocks).

## 8. Risks
Tests that rename a community then request its old URL now get a 301: post Address explicitly or assert the redirect. Keep site.css LF when hashing.
