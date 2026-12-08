# S4 design: team pages

Date: 2026-12-08. Architect design for slice S4 (`BUILD_SLICES.md`). The implementer builds from this file; where it disagrees with the S4 entry in `BUILD_SLICES.md` as it stood before today, this file wins (the entry now points here). Authority order is unchanged (`DESIGN_DECISIONS.md`): owner requirements, the handoff spec, then the architect docs; for appearance, the owner's corrections, the visual handoff (`team-reference.html`), then the spec.

Read first: `ARCHITECTURE.md` section 3, `BROKERAGE_SITE_DESIGN.md` (BD) 3.1, 3.2, 4, 7, 8, `BUILD_SLICES.md` V1.6 and S4, `PHOTO_CREDITS.md`, `DESIGN_DECISIONS.md` V-6 and V-7, spec section 6 (`/our-team` and the three profiles) and section 10 (titles).

## 1. What S4 delivers

- `Agent` table, seeded from the embedded `agents.json`, all three **unapproved**.
- Public pages `/our-team` and `/our-team/{slug}`; home sections 4 (Meet Karly) and 5 (agent cards).
- Admin **Team**: list, editor, approve (with confirmation screen), hide, verify phone, portrait selection.
- Focal point on photographs, so a portrait crops well at `3/4` and `4/5`.
- `Person` and `BreadcrumbList` JSON-LD on profiles.
- `LiveRoutes`, navigation, footer and launch gate G5 wired to real data.

Not in S4: the agent inquiry form (S6; until then **Connect With {first name}** links to `/contact?agent={slug}`), the sitemap, Open Graph and the brokerage JSON-LD node (S10), adding or deleting agents in admin (the three are seeded; an agent who leaves is hidden), any testimonial, statistic or rating.

## 2. Decisions

| # | Topic | Decision | Why |
| --- | --- | --- | --- |
| T-1 | URLs | `/our-team` and `/our-team/{slug}`. No `/team` route and no redirect from it | The spec's sitemap is the authority for URLs (`DESIGN_DECISIONS.md` row 6). Nothing has ever been live at `/team` |
| T-2 | Biographies | `Agent.Bio` is seeded **blank** for all three. The `bio` text in `agents.json` is not imported. A blank bio renders nothing: no placeholder, no generated sentence | The handoff bios state experience and representation history nobody has confirmed ("With experience in Houma...", "With experience representing buyers and sellers..."). Owner rule: no fabricated bios. Each agent supplies her own text in admin |
| T-3 | Other seeded facts | `role` and `areas` are imported. `phoneCandidate` is imported unverified (never rendered until verified). Email, licence line: blank | Role and areas are shown on the approval confirmation screen before anything is public, so the owner confirms them at that moment. Nothing else is stated about an agent |
| T-4 | How portraits reach production | **Uploaded in admin** (Photos), then chosen on the agent's editor, then the agent is approved. Portrait files are **not committed** and there is no portrait seed set | See 2.1 |
| T-5 | Approval | Always a person's action in admin, in each environment. The seeder never sets `Approved`. The owner's approval of the supplied portraits (2026-12-08) is the instruction to do it in production after the S4 deploy; it is not encoded in data | Fixed requirement 5; the seeder never updates rows (D1.1) |
| T-6 | Two portrait slots | `PhotoMedia` (card, `3/4`, required for approval) and `ProfilePhotoMedia` (optional; the larger `4/5` portrait on the profile page and, for the broker, the home feature; falls back to `PhotoMedia`) | Sarah has a primary and an alternate. One optional column also covers a separate feature portrait for Karly (slot K1) without a gallery |
| T-7 | Cropping | No server-side crop and no crop tool. `object-fit: cover` plus a **focal point** stored on the photograph: `FocusX` and `FocusY`, each one of 0, 25, 50, 75, 100, applied by CSS classes | Inline styles are forbidden (guard test, future CSP), so the position must be a class. Five steps per axis is enough for a head-and-shoulders portrait and needs no script. Derivatives stay uncropped, so one upload serves every shape |
| T-8 | Structured data type | Profile: `Person` with `worksFor` pointing at the brokerage `RealEstateAgent` node (`{origin}/#brokerage`). The agent is **not** typed `RealEstateAgent` | `RealEstateAgent` is a `LocalBusiness` subtype. Typing three people as local businesses at one address would contradict the single-NAP rule and the Google Business Profile. The spec asks for exactly this (section 10) |
| T-9 | JSON-LD timing | S4 creates `Seo/JsonLdBuilder` with the profile graph only. S10 adds the brokerage node, `Article` and the rest to the same class | The profile is new here and its rules (phone only when verified, no email) are best tested with the page |
| T-10 | Unapproved names in metadata | The seeded `/our-team` meta description names all three agents. When it contains the name of an agent who is not public, the page uses a computed description naming only public agents | Otherwise approving Karly alone would publish Angela's and Sarah's names |
| T-11 | Karly's headshot | Used as supplied, on the owner's decision. It is 960 x 960 and looks digitally retouched. Recorded as `OwnerSupplied` with a rights note saying so. This is a recorded exception to the wording of `PHOTO_CREDITS.md` rule 1; the rule's purpose (no invented person, no stock person) is met because the photograph shows Karly | Owner chose it. See "Needs the owner" for the quality limit |
| T-12 | Fishing photographs | Not used by default. If the owner wants one, it is uploaded and chosen as Karly's `ProfilePhotoMedia` (which also puts it in the home feature). No code depends on them | They are candid and off the "Timeless Elegance" register, but real and local. An owner call, costing no build work either way |
| T-13 | Draft preview | Unchanged. `Content:ShowDrafts` keeps showing the text-only draft of home sections 4 and 5 while the real section is not live. `/our-team` and profiles are 404 until approved in every environment. The admin approval screen is the preview | A draft card without a portrait would be an empty box (V-6) |
| T-14 | Agent list | Fixed at the three seeded rows; no create or delete screen | Scope. Slugs are the spec's and never change |

### 2.1 Portrait delivery (T-4)

Options considered:

1. **Admin upload (chosen).** After the S4 deploy, sign in at the admin host, upload the four portraits under Photos, choose them on each agent, approve.
2. Commit the originals under `Data/Seed/portraits/` and add a `portraits-1` seed set like `photos-1`.
3. Copy derivative files to the server by FTP and insert `Media` rows by SQL.

Why option 1:

- **Approval needs a person in production admin anyway** (T-5). Uploading in the same sitting adds four form posts. A seed set would save those and nothing else.
- **Privacy and permanence.** The repository is on GitHub. A committed portrait stays in history after the agent leaves or asks for it to be removed. `PHOTO_CREDITS.md` already says owner-supplied photographs are not in the repository.
- **It is the tested path.** The S3 pipeline (magic bytes, EXIF strip, derivatives, provenance) runs on every upload; option 3 bypasses it.
- **Deploys keep working.** Nothing new is published. `App_Data/media` is excluded from the publish output and `SkipExtraFilesOnServer` leaves it alone (runbook 1.6), so portraits survive every redeploy exactly as other uploads do.
- **Replacement is the normal case.** New headshots will come; the owner replaces them in admin with no deploy.

Costs accepted: the media folder is the only server copy, so the runbook backup of `Media:Path` matters (already a runbook item); the originals stay with the owner (keep `.local/portraits` backed up outside git). Development and screenshots use the same route: upload in the local admin (5.3).

## 3. Data

### 3.1 `Agent` (new table `Agents`)

| Property | Type | Notes |
| --- | --- | --- |
| `Name` | 200, required | |
| `Slug` | 100, unique index | From `agents.json`; read-only in admin |
| `Role` | 100 | "Broker & Owner", "Real Estate Agent" |
| `Bio` | max | Blank in the seed. Rendered through `SafeText` |
| `AreasText` | max | One area per line |
| `Phone` | 50 | Shown as typed |
| `PhoneVerified` | bool | |
| `Email` | 200 | Routing only (S6); never rendered |
| `LicenseText` | 300 | Blank in the seed; rendered on the profile when filled |
| `PhotoMediaId` / `PhotoMedia` | int? | Card portrait |
| `ProfilePhotoMediaId` / `ProfilePhotoMedia` | int? | Optional larger portrait (T-6) |
| `IsBroker` | bool | Karly; not editable |
| `SortOrder` | int | Seeded 10, 20, 30 |
| `Approved` | bool | |
| `MetaDescription` | 500 | Seeded from the spec |

Plus `Id`, `CreatedUtc`, `UpdatedUtc` (`Entity`). **No other property.** A test compares the property list with this table (no statistic, rating, sales, award or years field can be added quietly).

Both media foreign keys are `OnDelete(DeleteBehavior.NoAction)` (SQL Server refuses two set-null paths to one table); `MediaDelete` clears them in code (5.4).

One rule decides what is public, in one place (a method on `Agent`, used by every reader):

```text
IsPublic = Approved
        && Name and Role are not blank
        && PortraitOk(PhotoMedia)
PortraitOk(m) = m is not null && !m.IsDecorative && m.Alt is not blank
             && m.Source is OwnerSupplied or Commissioned
```

`ProfilePhotoMedia` is used only when `PortraitOk`; otherwise the page falls back to `PhotoMedia`. Admin prevents an approved agent from reaching a state where `IsPublic` is false (5.2, 5.4); the predicate is the backstop.

### 3.2 `Media` additions

`FocusX` and `FocusY`: `int`, default 50, allowed values 0, 25, 50, 75, 100 (validated on save). `MediaImage` gains `FocusClass`, for example `"focal fx-25 fy-0"`; blank when both are 50.

### 3.3 Migration

One migration, `AddAgents`: table `Agents` with the unique slug index and the two foreign keys; columns `Media.FocusX`, `Media.FocusY` (not null, default 50). Production receives it through the idempotent script as usual.

### 3.4 Seed

- `Seeder`: new list set **`agents-1`** (same rule as `faq-1`): when no `SeedSet` row has that name, insert the rows of `agents.json` only if `Agents` is empty, then record the set, in the same save.
- Mapping: `slug`, `name`, `role` as given; `areas` joined with `\n` into `AreasText`; `phoneCandidate` to `Phone` (null to blank); `phoneVerified` to `PhoneVerified`; `approved` to `Approved` (all false); `email` null to blank; **`bio` ignored** (T-2); `photo` ignored. `IsBroker` true for `karly-rodrigue`. `SortOrder` 10, 20, 30 in file order. `MetaDescription`: `Meet {Name} at Beautiful Day Realty in Houma, Louisiana, and discuss your next real estate move.` (spec section 10).
- `agents.json` stays byte-identical to the handoff (existing guard test).
- `content.json`, new keys:

| Key | Text |
| --- | --- |
| `home.4.eyebrow` | `Meet your local broker` |
| `home.5.eyebrow` | `The people behind Beautiful Day` |
| `our-team.1.eyebrow` | `The people behind Beautiful Day` |
| `our-team.1.headline` | `Real people.\nReal connections.` |
| `our-team.1.body` | `Meet the local professionals behind Beautiful Day Realty.` |
| `our-team.2.headline` | `Our team` |
| `our-team.3.headline` | `Find the right person to guide you.` |
| `our-team.3.body` | `Tell us what you need and we can help you get started.` |
| `agent.2.headline` | `Local perspective` |

- `home.5.headline` changes from `Real people. Real connections.` to `Real people.\nReal connections.` (line break only) in `content.json`, and for existing databases through a new content update set **`content-3`** in `content-updates.json` (applies only where the stored text still equals the old text).
- The reference page's intro sentence ("Local professionals who understand our communities...") and closing band wording are **not** used: the reference governs layout, the spec governs copy (same reasoning as V-14).
- Add the nine keys to the admin content grouping so they appear under "Our Team" / "Home" with descriptive labels (as the last commit did for existing blocks).

### 3.5 Reading

`SiteSnapshot` gains `Agents`: every agent, `AsNoTracking`, with `PhotoMedia` and `ProfilePhotoMedia` included, ordered by `SortOrder` then `Id`. Helpers: `PublicAgents` (those with `IsPublic`), `PublicAgent(slug)`, `Broker` (the public agent with `IsBroker`, or null). Admin saves call `Content.Invalidate()` as elsewhere.

`LiveRoutes`:

- Add `"our-team"` to `Implemented`. `IsLiveAsync("our-team")` is true when the page row is published **and** `PublicAgents` is not empty.
- A key of the form `our-team/{slug}` (what `KeyForHref` returns for a profile link) is live when `PublicAgent(slug)` is not null. This keeps `Cta` and the internal-links test working for profile links.

The header and footer already list `our-team`; they need no change beyond this.

## 4. Public pages

All static SSR, built from `SectionIntro`, `TileGrid`, `ImageTile`, `.split-feature`, `ClosingBand`, `Breadcrumbs`, `Cta`. New CSS uses existing tokens only.

### 4.1 Shared pieces

- **`AgentCard.razor`** (`Components/Shared`): wraps `ImageTile` with `Ratio="3/4"`, `Centered`, `AsButton`, `Title` = name, `Role` = role, `LinkLabel` = `Meet {first name}`, `Href` = `/our-team/{slug}`, `Media` = `MediaImage.From(PhotoMedia)`. First name is the first whitespace-separated token of `Name`. The link text "Meet Karly" is distinct per card, so no hidden text is needed.
- **`ImageTile`**: accept `Ratio="3/4"` (class `tile__media--portrait`, `aspect-ratio: 3/4` at **every** width; a portrait is never cropped to `4/3` on a phone) and put `Media.FocusClass` on the `img`.
- **CSS** (`site.css`):

```css
.focal { object-position: var(--fx, 50%) var(--fy, 50%); }
.fx-0 { --fx: 0%; } .fx-25 { --fx: 25%; } .fx-75 { --fx: 75%; } .fx-100 { --fx: 100%; }
.fy-0 { --fy: 0%; } .fy-25 { --fy: 25%; } .fy-75 { --fy: 75%; } .fy-100 { --fy: 100%; }
.tile__media--portrait { aspect-ratio: 3/4; }
```

  `.split-feature__media` keeps its default `object-position: center top`; `.focal` (declared after it) overrides it when a focal point is set. Apply `FocusClass` wherever a `MediaImage` is rendered with `object-fit: cover` (`Hero`, `ImageTile`, the split feature, the profile portrait).
- **`PageHead`**: add an optional `Description` parameter that overrides the page row's description, so data-driven pages can pass title and description.
- **Phone link**: move the duplicated `tel:` builder (in `NapBlock` and `ContactPanel`) to one helper in `Common/` and use it for agent phones.

### 4.2 `/our-team` (`Pages/OurTeam.razor`, `LivePageBase`, key `our-team`)

1. `Breadcrumbs`: Home / Our Team.
2. Ivory section (`section section--v1`), `container`:
   - Intro as `SectionIntro` but with the heading as the page's **`h1`**: add a `Level` parameter (1 or 2, default 2) to `SectionIntro`. Eyebrow `our-team.1.eyebrow`, headline `our-team.1.headline` with `EmphasiseLastLine` (second line in real italic), body `our-team.1.body`.
   - `<h2 class="visually-hidden">` with `our-team.2.headline` ("Our team"), so the cards' `h3` do not skip a level.
   - `TileGrid` of `AgentCard` for `PublicAgents`, in order. With one or two public agents the cards sit left-aligned in the three-column track; no placeholder.
3. `ClosingBand` with `our-team.3.*` and `Cta` **Contact Us** to `/contact`.

Meta: title from the page row. Description per T-10: the stored description, unless it contains (ordinal, ignoring case) the `Name` of any agent who is not public; then `Meet {names} at Beautiful Day Realty in Houma.` with the public names joined as "A", "A and B" or "A, B and C" (with all three this is the spec's sentence).

### 4.3 `/our-team/{slug}` (`Pages/AgentProfile.razor`)

Not a `SitePage`; it injects `SiteContent`, looks up `PublicAgent(Slug)` and calls `Navigation.NotFound()` when null (same 404 path as `LivePageBase`).

1. `Breadcrumbs`: Home / Our Team (link) / {Name}.
2. Section 1, ivory, `.split-feature`:
   - Left: portrait (`ProfilePhotoMedia` when `PortraitOk`, else `PhotoMedia`), class `split-feature__media` plus `FocusClass`, `4/5`, `sizes="(min-width: 48rem) 45vw, 100vw"`, explicit `width` and `height`, **`loading="eager"` and `fetchpriority="high"`** (it is the largest element on the page).
   - Right: `h1` {Name}; role as `p.tile__role`; `LicenseText` when filled (plain paragraph, small); `Bio` through `RichText` **only when filled**; phone as a link (`tel:` helper, visible text is the number as stored) **only when `PhoneVerified` and filled**; button **Connect With {first name}** to `/contact?agent={slug}`.
   - The email is never rendered, in markup, `mailto:` or JSON-LD.
3. Section 2, taupe, only when `AreasText` has at least one non-blank line: `h2` from `agent.2.headline`, the areas as a `<ul>`, and `Cta` **Explore Communities** to `/communities` (absent until communities are live, by the existing rule).
4. Section 3 (agent inquiry form) arrives in S6. Nothing stands in for it.

Meta: title `{Name} | Beautiful Day Realty`; description `MetaDescription` when filled; canonical from the path as now.

### 4.4 Home (`Pages/Home.razor`)

- **Section 4, Meet Karly**: rendered when `Snap.Broker` is not null. Taupe section, `.split-feature`: portrait left (`ProfilePhotoMedia` when `PortraitOk`, else `PhotoMedia`; `4/5`; lazy), right: eyebrow `home.4.eyebrow`, `h2` `home.4.headline`, body `home.4.body`, `Cta` **Meet Our Team** to `/our-team`.
- **Section 5, agent cards**: rendered when `PublicAgents.Count >= 2`. Ivory section, `SectionIntro` (eyebrow `home.5.eyebrow`, headline `home.5.headline` with `EmphasiseLastLine`, body `home.5.body`), `TileGrid` of `AgentCard`.
- When a section is not rendered and `Drafts.Enabled`, keep today's text-only draft `ContentSection` for it (T-13). Sections 6 to 8 are untouched.

### 4.5 Structured data

`Seo/JsonLdBuilder.AgentProfile(origin, settings, agent)` returns one JSON string, emitted by the profile page as a single `<script type="application/ld+json">` (the one script element the guard test allows). Nothing is emitted when `Site:CanonicalOrigin` is blank.

```json
{
  "@context": "https://schema.org",
  "@graph": [
    {
      "@type": "Person",
      "@id": "{origin}/our-team/{slug}#person",
      "name": "{Name}",
      "jobTitle": "{Role}",
      "url": "{origin}/our-team/{slug}",
      "image": "{origin}/media/{FileName}-{w}.webp",
      "telephone": "{Phone}",
      "worksFor": { "@type": "RealEstateAgent", "@id": "{origin}/#brokerage", "name": "{LegalName}", "url": "{origin}/" }
    },
    {
      "@type": "BreadcrumbList",
      "itemListElement": [
        { "@type": "ListItem", "position": 1, "name": "Home", "item": "{origin}/" },
        { "@type": "ListItem", "position": 2, "name": "Our Team", "item": "{origin}/our-team" },
        { "@type": "ListItem", "position": 3, "name": "{Name}", "item": "{origin}/our-team/{slug}" }
      ]
    }
  ]
}
```

- `image` is the card portrait (`PhotoMedia`) at `MediaWidths.Default`.
- `telephone` only when `PhoneVerified` and filled. `jobTitle` only when `Role` is filled.
- Never emitted: `email`, `description`, `hasCredential`, licence numbers, `award`, `aggregateRating`, `review`, `sameAs`, `knowsAbout`, sales or experience figures.
- Built with `System.Text.Json` objects and the default encoder (which escapes `<`, `>` and `&`), never by string concatenation.
- `/our-team` emits no JSON-LD in S4. S10 adds the brokerage node (the `@id` above is the one in `brokerage.schema.template.json`), breadcrumbs on other pages, and lists `/our-team` and each public profile in the sitemap.

## 5. Admin

Static SSR forms on `AdminPageBase`, `[Authorize(Roles = "Admin")]`, antiforgery on every post, Post/Redirect/Get. Add **Team** to the admin navigation after Pages.

### 5.1 `/admin/team` (`TeamIndex.razor`)

A table, one row per agent in sort order: portrait thumbnail (smallest derivative) or the text "No portrait"; name (link to the editor); role; status, one of **Public**, **Hidden** (not approved), **Approved but not shown** (approved while `IsPublic` is false; says why); phone status ("verified", "not verified, not shown", "none"). Above it, one sentence: nothing about an agent is public until she is approved.

### 5.2 `/admin/team/{id}` (`TeamEdit.razor`)

| Field | Control and rules |
| --- | --- |
| Name | Required, 200 |
| Web address | Read-only text: `/our-team/{slug}` |
| Role | Required, 100 |
| Biography | Textarea, optional. Hint: "Written or approved by the agent. No sales figures, rankings, awards or years of experience unless she has confirmed them. Leave blank to show none." |
| Service areas | Textarea, one per line, optional. Hint: "Leave blank to hide the section." |
| Phone | 50. Hint: "Shown exactly as typed." |
| Phone verified | Checkbox. Stored as `ticked && phone is not blank`. Hint: "Tick only after the agent has confirmed this is her direct number. Unticked, the number is never shown." Error when ticked with a blank phone |
| Email for inquiries | Optional, validated with `SettingsValidator.IsEmail`. Hint: "Never shown on the site." |
| Licence line | 300, optional |
| Search description | 500 |
| Order | Integer |
| Card portrait | `<select>`: "None" plus every `Media` row for which `PortraitOk` holds (so stock, unknown-source and decorative photographs are not offered). Hint links to Photos: "Upload under Photos first and answer 'Our own photo' or 'Hired photographer'." |
| Profile portrait | Same list. "None (use the card portrait)" |

- Saving never changes `Approved`.
- For an **approved** agent the save is refused, with field errors, if it would clear the card portrait or blank the name or role ("Hide the profile first, or choose another portrait").
- Below the form: the status and one of two links, **Review and approve** or **Hide this profile**.
- Edits to an approved agent are public on the next request, like all content.

### 5.3 Approve and hide

`/admin/team/{id}/approve` (`TeamApprove.razor`):

- GET shows **exactly what will become public**, rendered as data, not as a promise: name, role, the card portrait and (when set) the profile portrait as images with their alt text, the biography or the line "No biography: the profile will show none", the service areas or "No service areas: that section will not appear", the phone **only if verified** (otherwise "Phone: not shown, not verified"), the licence line or "none", and the fixed line "Email: never shown". Then where she will appear: `/our-team`, her profile, the navigation, and (broker) the home feature; the home cards once two agents are public.
- If a precondition fails (name, role, `PortraitOk(PhotoMedia)`; a set profile portrait must also be `PortraitOk`) the page lists what is missing and renders **no approve button**. POST re-checks the same conditions.
- POST sets `Approved = true`, invalidates the cache, redirects to the editor with the saved notice.

`/admin/team/{id}/hide` (`TeamHide.razor`): confirmation ("Her profile returns to not found and her card is removed"), POST sets `Approved = false`.

### 5.4 Photos (existing screens)

- `MediaEdit`: add two selects, **Focus, left to right** (Left, Left of centre, Centre, Right of centre, Right) and **Focus, top to bottom** (Top, Upper, Middle, Lower, Bottom), mapping to 0/25/50/75/100. Hint: "Which part stays in view when the photograph is cropped to fit." Also on the upload form in `MediaIndex`, defaulting to Centre and Middle.
- `MediaEdit` refuses, with a field error, changing `Source` to Stock or Unknown, ticking decorative, or blanking the alt text while the photograph is a portrait of an **approved** agent.
- `MediaDelete`: list agents in "used by". On delete, clear `PhotoMediaId` / `ProfilePhotoMediaId` in code; an agent who loses her **card** portrait is set to `Approved = false` in the same save, and the confirmation text says so before the button is pressed.
- Dashboard: gate **G5** is met when `Snap.Broker` is not null; its detail text becomes "Add Karly's portrait and approve her profile under Team." and its link `/admin/team`. The "source unknown, in use" list also counts agent portraits. Add a "Team" line: how many agents are public and how many are hidden.

### 5.5 The supplied portraits

Files are in `.local/portraits/` (git-ignored). Upload each under Photos with source **Our own photo**, photographer blank (unknown), then choose it on the agent. Suggested values, checked against the files; adjust the focus by eye on the approval screen.

| File | Size | Use | Alt text | Focus X / Y | Permission note |
| --- | --- | --- | --- | --- | --- |
| `karly-rodrigue-headshot.jpg` | 960 x 960 | Karly, card portrait (and profile and home feature by fallback) | Portrait of Karly Rodrigue | 50 / 50 | Supplied by Karly Rodrigue, 2026-12-08. Digitally retouched image; owner approved its use. Photographer not recorded. |
| `angela-fanguy-headshot.jpg` | 2273 x 2576 | Angela, card portrait | Portrait of Angela Fanguy | 25 / 0 | Supplied by the owner, 2026-12-08, with the agent's agreement. Photographer not recorded. |
| `sarah-smith-1.jpg` | 1717 x 2576 | Sarah, card portrait | Portrait of Sarah Smith | 50 / 25 | As above |
| `sarah-smith-2.jpg` | 1717 x 2576 | Sarah, profile portrait | Sarah Smith leaning against a brick wall | 50 / 25 | As above |
| `karly-rodrigue-fishing-1.png`, `-fishing-2.jpg` | 1284 x 2407, 1932 x 2576 | Not used unless the owner asks (T-12). If used: Karly's profile portrait, focus 75 / 50 for `-1` | (written at upload) | | |

Crop arithmetic behind those values: a square source in a `3/4` frame keeps 75 % of its width, so only X matters; Angela's source (ratio 0.88) keeps 85 % of its width and her face sits left of centre; Sarah's sources (ratio 0.67) keep 89 % of their height at `3/4` and 83 % at `4/5`, with the face in the upper quarter.

Karly's file is below the slot minimum in `PHOTO_CREDITS.md` (1200 x 1600): its largest derivative is 960 px wide, which is sharp on the cards and adequate, not crisp, in the `4/5` home feature on high-density screens. Never upscale it.

Update the "Owner-supplied photographs" table in `PHOTO_CREDITS.md` when each is uploaded to production.

## 6. Visibility rules (summary, each one tested)

| State | Result |
| --- | --- |
| Fresh database | Three agents exist, none approved. `/our-team` and the three profiles are 404. "Our Team" is in no navigation or footer. No agent's name appears on any public page, in any meta tag or in JSON-LD |
| Karly public only | `/our-team` (one card), her profile, the nav and footer links and home section 4 are live. Home section 5 stays hidden. Angela's and Sarah's names appear nowhere, including the `/our-team` description (T-10) |
| Two or more public | Home section 5 appears. Order follows `SortOrder`: Karly, Angela, Sarah |
| Approved, portrait missing or stock or decorative | Not public (backstop); admin list says "Approved but not shown" |
| Phone | Only when `PhoneVerified`; Sarah has none stored |
| Email | Never |
| Bio blank | No bio element, no placeholder |
| Areas blank | No "Local perspective" section |
| Hidden again | Profile 404, card gone, on the next request |
| `our-team` page unpublished | Not possible in admin (only the four service pages can be switched off); the rule still requires `Published` |

## 7. Accessibility

- One `h1` per page: the intro heading on `/our-team`, the name on a profile. Order `h1`, `h2` (visually hidden "Our team"), `h3` (names) on `/our-team`; `h2` then `h3` in the home sections.
- The italic second line of the heading is `em` inside the heading, real italic face (already loaded on home; add the italic preload on `/our-team` only if the layout shifts without it, and report CLS).
- Portraits are informative: alt text required ("Portrait of {Name}"); a decorative photograph cannot be a portrait. The image is not a link; the button is the only link in a card, so there is one tab stop per card and its name ("Meet Karly") is unique on the page.
- Buttons and links at least 24 px high with spacing (44 to 48 preferred, as the existing `.button`). Focus ring visible on ivory and taupe.
- Phone link text is the number; its accessible name is the number (no icon-only link).
- Reading and tab order equal visual order at every width: portrait, name, role, button; on the profile at one column the portrait comes first, then the text.
- Reflow: no horizontal scroll at 320 px and at 200 % text; three columns from 48rem, one below.
- Admin: every control labelled, errors in the summary and beside the field with `aria-invalid` and `aria-describedby` (existing `Field` pattern); the approval screen is a plain document with headings and one submit button; all of it works without scripting.
- Axe: zero violations on `/`, `/our-team`, a profile with areas and a profile without, with agents public (the sweep needs a fixture, section 8).

## 8. Tests to add

Helpers: `SiteFactory.AddPortraitAsync(source = OwnerSupplied)` (a `TestImages.Make(900, 1200)` through `MediaLibrary`) and `SiteFactory.MakeAgentPublicAsync(slug)` (portrait plus `Approved`, then invalidate). No real portrait is used in any test.

Integration (`TeamTests.cs`):

1. Fresh database: three agents, slugs and order as `agents.json`, none approved, `Bio` blank for all, Sarah's `Phone` blank, Karly `IsBroker`; `/our-team` and the three profile URLs return 404; header and footer have no "Our Team"; none of the three names appears in the HTML of any public route (body, `title`, meta).
2. Seeding twice adds no agent; an agent deleted or edited by hand is not restored (`agents-1` recorded).
3. `content-3`: applied once; an edited `home.5.headline` is left alone.
4. Karly public only: `/our-team` 200 with one card; her profile 200; nav and footer link present; home has the Karly feature and **no** agent-card section; "Angela Fanguy" and "Sarah Smith" appear nowhere on `/`, `/our-team` or her profile, including the meta description.
5. All three public: `/our-team` has three cards in order, each with an `img` (non-empty `alt`, `width`, `height`, `srcset`, class `tile__media--portrait`), an `h3`, the role, and a link "Meet {first}" to the right profile; the `h1` normalises to "Real people. Real connections." with the last line inside `em`; the meta description equals the spec's sentence; home shows section 5.
6. Profile: `h1` is the name; title `{Name} | Beautiful Day Realty`; breadcrumb; "Connect With {first}" goes to `/contact?agent={slug}`; no phone unless verified, and when verified a `tel:` link; an email set on the agent appears nowhere in the response; blank bio produces no bio element; filled bio renders through `SafeText` (a `<script>` typed into it is not markup); no areas, no "Local perspective" section; with areas, the list has one item per line.
7. Profile portrait: with `ProfilePhotoMedia` set, the profile image is that file and the card still uses `PhotoMedia`; the home feature uses the broker's profile portrait when set.
8. Backstop: an approved agent whose portrait is switched to `Stock` by direct database edit is not public (404, no card).
9. Hiding returns the profile to 404 and removes the card and, for the last public agent, the nav link.
10. Focal point: a `Media` with `FocusX = 25`, `FocusY = 0` renders `class` containing `focal fx-25 fy-0`; 50/50 adds no class; a value outside the five steps is refused on save.
11. JSON-LD: the profile has exactly one `application/ld+json` script; it parses; the `Person` node has the name, `jobTitle`, absolute `url` and `image`, `worksFor.@id` ending `/#brokerage`; `telephone` present only when verified; the properties `email`, `aggregateRating`, `review`, `award`, `hasCredential` and `description` are absent; `/our-team` has no such script; a name containing `</script>` cannot close the element.
12. Internal links on `/`, `/our-team` and a profile all return 200 (extend the existing test with agents public).

Admin (`AdminTeamTests.cs`):

13. `/admin/team*` requires sign-in and the admin host (extend the existing guard theory); posts without antiforgery are refused.
14. Approve is impossible without a portrait: the GET has no approve button and lists the reason; a forged POST leaves `Approved` false. The same with a portrait whose source is `Stock`.
15. The portrait selects list no stock, unknown-source or decorative photograph.
16. The approval screen shows the unverified phone as "not shown" and does not present it as public; the email line says "never shown".
17. Approving, then editing the role, changes the public page without a restart; clearing the card portrait of an approved agent is refused.
18. Phone verified cannot be saved with a blank phone.
19. Deleting a photograph that is an approved agent's card portrait hides the agent; `MediaEdit` refuses to turn an in-use approved portrait into stock or decorative.
20. Dashboard: G5 open on a fresh database, met once Karly is public.

Guard / unit:

21. `Agent` has exactly the properties in 3.1 (reflection).
22. `agents.json` still identical to the handoff copy (exists); no `.jpg`, `.png` or `.webp` file whose name contains an agent's slug is tracked under `src/` (portraits are never committed).
23. Existing guards stay green: no inline style, no phone-shaped literal in Razor, no colour literal outside `:root`, tokens equal, one `h1`, ordered headings.

Accessibility project: a fixture with all three agents public (synthetic portraits); add `/our-team`, `/our-team/karly-rodrigue` (areas) and `/our-team/angela-fanguy` (no areas) to the axe sweep and to the 320 px / 200 % reflow check; rerun the home sweep with sections 4 and 5 present. Admin sweep: `/admin/team`, the editor and the approval screen.

## 9. Implementation order

1. **Entity and migration.** `Agent`, `Media.FocusX/FocusY`, `SiteDbContext` (set, index, two `NoAction` keys), migration `AddAgents`. Test 21.
2. **Seed.** `agents-1` in `Seeder`; new `content.json` keys; `content-3`; admin content labels. Tests 1 (data part), 2, 3.
3. **Reading.** `SiteSnapshot.Agents`, `IsPublic` / `PortraitOk`, `LiveRoutes` (`our-team`, `our-team/{slug}`). Add the test helpers.
4. **Focal point.** `MediaImage.FocusClass`, CSS, `ImageTile` `3/4`, selects in `MediaEdit` and the upload form. Test 10.
5. **Public pages.** `AgentCard`, `SectionIntro.Level`, `PageHead.Description`, the `tel:` helper, `OurTeam.razor`, `AgentProfile.razor`. Tests 4 to 9, 12.
6. **Home.** Sections 4 and 5 with the draft fallback.
7. **JSON-LD.** `Seo/JsonLdBuilder.AgentProfile`. Test 11.
8. **Admin.** `TeamIndex`, `TeamEdit`, `TeamApprove`, `TeamHide`, nav entry, `MediaEdit` / `MediaDelete` rules, dashboard G5. Tests 13 to 20.
9. **Accessibility project** additions; guard test 22.
10. **Local acceptance with the real portraits.** Run Development against a seeded LocalDB; in the local admin upload the four portraits per 5.5, choose them, approve all three (this is also the manual test of the admin flow; a throwaway Playwright script may drive it, but nothing of the kind is added to the solution). Then the screenshot comparison in `BUILD_SLICES.md` S4: `/our-team` at 1920, 1440, 768 and 390 beside `team-reference.html`; also a profile and the two home sections at 1440 and 390; overflow check at 1024 and 320. Adjust focal points by eye and record the final values in the slice report.
11. **Docs.** Add "2.x The S4 release" to `DEPLOYMENT_RUNBOOK.md`: back up, apply the `AddAgents` script, deploy, smoke test (the three profile URLs are 404), then in admin: upload portraits, choose them, set focus, review and approve each agent, confirm `/our-team`, and confirm a redeploy leaves the portraits in place. Update the owner-supplied table in `PHOTO_CREDITS.md`.
12. Slice report. **No commit, push or deploy unless the owner asks.**

## 10. Needs the owner

None of these blocks building S4; several decide what is public afterwards.

1. **Karly's headshot.** It is 960 x 960, visibly retouched, and its background is a city street rather than anywhere local. It will be used as instructed. A larger original, or a new portrait, would look better in the home feature; say if one exists.
2. **Fishing photographs.** Use one as Karly's profile and home-feature portrait, or leave them out of S4 (default: out).
3. **Biographies.** Each agent supplies her own; profiles show none until then. The handoff's draft bios are not used because they claim unconfirmed experience.
4. **Service areas.** The handoff lists areas for Karly (Houma, Bayou Cane, Thibodaux, West End) and Sarah (seven places), none for Angela. They become public on approval; confirm or edit them on the approval screen.
5. **Phones.** Karly's and Angela's numbers are unverified candidates; tick "verified" only after each confirms. Sarah has none on file.
6. **Licence line per agent**, if Louisiana advertising rules or the brokerage want one on a profile. Blank until supplied.
7. **Photographer and permission.** Angela's and Sarah's portraits look professionally taken. Confirm the brokerage may use them on its website, and give the photographer's name if a credit is wanted or required.
8. **Who does the production step.** After the S4 deploy someone signs in to admin, uploads the four portraits and approves the three profiles (about ten minutes). Karly, or Randy on her instruction.
9. **Mixed portrait styles.** The three portraits differ in light, distance and background; the page will show that. Accepted for now, or wait for a consistent set.
