# S9 design: site notice

Written 2026-12-08 by the architect for a Sonnet implementer. Small slice, built after S6, S5, S7 and S8. Read `BROKERAGE_SITE_DESIGN.md` (BD) sections 3.3 and 4, `S7_GUIDES_DESIGN.md` (the hurricane guide) and `S6_LEAD_CAPTURE_DESIGN.md` section 3.3 (`TimeProvider`, `SiteTime`). **Where this file and BD or `BUILD_SLICES.md` disagree, this file wins.** American English throughout.

## 1. What S9 delivers

- One optional notice bar above the header on every public page: plain text, an optional link, an expiry time after which it disappears by itself.
- Two tones: `info` and `storm`. In storm tone the home page also shows a one-line pointer to the hurricane guide when that guide is public.
- Admin screen `/admin/notice`, usable on a phone.
- **No migration.** The notice is five `ContentBlock` rows.

## 2. Decisions

| # | Decision | Why |
| --- | --- | --- |
| N-1 | No `SiteNotice` table; blocks `notice.text`, `notice.link.url`, `notice.link.label`, `notice.tone`, `notice.until` | No schema change |
| N-2 | Activity is decided at render time from the clock, not from the cache: active when the text is filled, the stored expiry parses, and it is later than now. A notice with no expiry is **not** active; the editor requires one | It must switch itself off; an open-ended banner is forgotten |
| N-3 | The bar is ordinary text in a labeled `<aside>`, never `role="alert"` or a live region | It is present at page load; announcing it on every page would be noise |
| N-4 | No dismiss button | That needs script or a cookie; the bar is one line and expires |
| N-5 | Colors are existing surfaces only: `info` is linen with ink text, `storm` is ink with ivory text. No red, no icon | Tokens only; functional colors are for errors |
| N-6 | The storm pointer sits **directly under the home hero**, before the trust strip, not above the hero | The V3 section order starts with the hero; the notice bar itself is already at the very top |
| N-7 | The notice shows on public pages only (`MainLayout`), including the not-found and error pages; never in admin | |

## 3. Data (no migration)

| Block | Value |
| --- | --- |
| `notice.text` | Plain text, at most 240 characters. Blank: no notice |
| `notice.link.url` | Blank, a site path starting with one `/`, or an `https://` address; at most 300 characters |
| `notice.link.label` | At most 80 characters. The link renders only when both url and label are filled |
| `notice.tone` | `info` (default) or `storm` |
| `notice.until` | UTC instant in round-trip form, for example `2026-12-31T05:59:00Z`. Blank: inactive |
| `notice.storm.text` | Seeded: `Getting ready for a storm?` |
| `notice.storm.link` | Seeded: `Read our hurricane preparedness guide` |

Seed in `content.json`: only `notice.storm.text` and `notice.storm.link`. The five notice blocks are created by the admin screen on first save (the reader treats a missing block as blank). No update set.

`Common/SiteNotice.cs`:

```csharp
public sealed record SiteNotice(string Text, string? LinkUrl, string? LinkLabel, bool Storm, DateTime UntilUtc)
{
    public bool HasLink => LinkUrl is not null && LinkLabel is not null;
    public bool LinkIsExternal => LinkUrl is not null && LinkUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    /// The stored notice, or null when the text is blank or the expiry is missing or unreadable. Does not look at the clock.
    public static SiteNotice? Read(SiteSnapshot snap);
    public bool IsActive(DateTime nowUtc) => UntilUtc > nowUtc;

    public static bool IsAllowedLink(string url);   // "/path" (not "//", no backslash) or an https URL per SettingsValidator.IsHttpsUrl
}
```

`Read` drops a link whose url fails `IsAllowedLink` (the notice still shows, without the link). `notice.until` is parsed with `DateTime.TryParse(…, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal)`.

## 4. Public rendering

### 4.1 `Components/Layout/NoticeBar.razor` (new)

`MainLayout.razor` becomes: `SkipLink`, **`NoticeBar`**, `SiteHeader`, `main`, `SiteFooter`. The skip link stays first.

```html
<aside class="notice-bar notice-bar--storm surface-ink" aria-label="Site notice">     <!-- or: notice-bar surface-linen -->
  <div class="container">
    <p>Our office is closed Monday for the holiday. <a href="/contact">Contact us</a></p>
  </div>
</aside>
```

- Injects `SiteContent` and `TimeProvider`; renders nothing unless `SiteNotice.Read(snap)` is not null and `IsActive(time.GetUtcNow().UtcDateTime)`.
- Text is rendered encoded (no `SafeText`, no markup). An external link goes through `ExternalLink` (destination = the label); an internal one is a plain anchor, and is rendered only when `Routes.IsLiveAsync(LiveRoutes.KeyForHref(url))` (BD 3.2 rule 1: never a link to a page that is not live).
- CSS (new, tokens only): `.notice-bar { padding: 10px 0; font-size: .875rem; text-align: center; }`, `.notice-bar p { margin: 0; }`, `.notice-bar a { font-weight: 600; text-decoration: underline; display: inline-flex; align-items: center; min-height: 24px; }`. The text wraps freely; no fixed height; no truncation. Print: `.notice-bar { display: none; }`.
- The header is not sticky, so the bar never covers focus.

### 4.2 Storm pointer on home (`Home.razor`)

Directly after `<Hero>`, before `TrustStrip`, when the active notice is storm tone **and** `Snap.PublicGuide("hurricane-preparedness")` is not null **and** both `notice.storm.*` blocks are filled:

```html
<section class="storm-pointer surface-linen" aria-label="Storm preparation">
  <div class="container">
    <p>{notice.storm.text} <a href="/guides/hurricane-preparedness">{notice.storm.link}<span aria-hidden="true">&nbsp;→</span></a></p>
  </div>
</section>
```

CSS: same metrics as `.notice-bar`, left-aligned on wide screens is not needed; keep centered. The trust strip that follows is also linen; add a `1px solid var(--rule)` top border on `.storm-pointer + .trust-strip` so the two lines read as separate.

With the guide not public: bar only, no pointer. With an `info` notice: no pointer.

## 5. Admin: `/admin/notice` (`NoticeEdit.razor`)

`AdminLayout.Links`: add `("/admin/notice", "Notice")` after Guides. Standard admin page (`AdminPageBase`, `[Authorize]`, antiforgery, Post/Redirect/Get). Single column, full-width controls, no table: it must work at 360 px (storm days are phone days).

Top of the page, a status line computed with the clock: "A notice is showing now, until {Friday, December 12, 2026 at 5:00 PM} Central." / "No notice is showing." / "A notice is saved but it expired on {…}."

| Field (id) | Control | Rules |
| --- | --- | --- |
| Notice text (`Text`) | `textarea`, 3 rows, `maxlength="240"` | Required to save an active notice; max 240; line breaks become spaces |
| Tone (`Tone`) | Radio group: "General notice" (`info`), "Storm notice" (`storm`) | Default `info`. Hint on storm: "Also adds a link to the hurricane guide under the home page photograph, when that guide is published." |
| Show until: date (`UntilDate`) | `<input type="date">` | Required |
| Show until: time (`UntilTime`) | `<input type="time">`, default `23:59` | Required. Both are read as **America/Chicago** wall time and converted to UTC (`TimeZoneInfo.ConvertTimeToUtc`; an invalid local time in the spring gap moves forward one hour). Must be in the future; must be at most 60 days ahead ("Choose a time within the next 60 days.") |
| Link address (`LinkUrl`) | text | Optional; must pass `SiteNotice.IsAllowedLink`: "Enter a page on this site such as /contact, or an address that starts with https://." |
| Link text (`LinkLabel`) | text, max 80 | Required when the address is filled, and the reverse: "Enter both the link address and the link text, or neither." |

Buttons (two forms with distinct `@formname`s):

- **Save notice**: validate, upsert the five blocks, `Content.Invalidate()`, redirect with the saved notice.
- **Remove notice now**: sets `notice.text` to blank (other fields kept for next time), invalidates, redirects.

When editing an existing notice the date and time fields show the stored instant converted back to Central time.

Generic Content screen: leave the `notice` group out of `ContentGroups` **except** `notice.storm.text` and `notice.storm.link`, which stay editable there (simplest: filter the five keys by name, not the group).

Dashboard: one line in a "Notice" panel: the same status sentence with a link to the screen.

## 6. Visibility rules (each one tested)

1. No text, no expiry, an unreadable expiry, or an expiry in the past: nothing renders, on any page, with no admin action.
2. An active notice renders once on every public page, above the header, and not on any `/admin` or `/account` page.
3. The link renders only with both parts, only when allowed, and an internal link only when its target is live.
4. Storm pointer: only on `/`, only for an active storm notice, only when the hurricane guide is public.
5. Expiry is honored within the same request that crosses it (no 60-second cache lag beyond what the snapshot holds for the *text*, which is unaffected: expiry is compared at render).

## 7. Accessibility

- `<aside aria-label="Site notice">`: a named complementary landmark, first after the skip link, so it is read once in order and can be skipped past with the skip link.
- Not a live region, not an alert, no auto-focus, no motion.
- Contrast: ink on linen 11.9:1, ivory on ink 14:1 (existing pairs); link is underlined and bold, so not color-only; focus ring rules for dark surfaces must include `.notice-bar--storm` (it carries `surface-ink`, which the existing selector already covers).
- Wraps at 320 px and at 200 % text without clipping; link target at least 24 px tall (it is inline in a sentence, the WCAG 2.5.8 exception applies, and the min-height covers it anyway).
- Admin form: labels, hints tied with `aria-describedby`, `fieldset`/`legend` for the tone, standard error summary; date and time inputs are native.

## 8. Tests to add

`tests/BeautifulDay.Tests`:

1. `SiteNoticeTests`: `Read` for blank text, missing expiry, garbage expiry, each link shape (`/contact`, `//evil.example`, `http://…`, `https://…`, `javascript:…`); `IsActive` at one second before and after the expiry.
2. I (with an injected `TimeProvider`): active notice appears on `/`, `/buy`, `/contact`, the not-found page and a community page, exactly once, inside `aside[aria-label='Site notice']`, before `header`; it has no `role` attribute; advancing the clock past the expiry removes it without touching the database or the cache.
3. I: text containing `<b>` is rendered as text; a link to an unpublished page is not rendered; an external link carries the hidden "external site" text.
4. I: storm tone with the hurricane guide unpublished → bar present, no `.storm-pointer`; publish the guide (reviewed date and sources per S7) → pointer present on `/` only and linking to the guide; `info` tone → no pointer.
5. I admin: saving stores the five blocks with the expiry in UTC (Central 5:00 PM on a winter date is 23:00Z; on a summer date 22:00Z); past time refused; more than 60 days refused; address without text refused; "Remove notice now" hides it and keeps the other fields; the five keys are hidden from the generic Content list while `notice.storm.*` remain; the page is covered by the admin guard test.
6. Section-order test on home updated: hero, (storm pointer), trust, …

`tests/BeautifulDay.A11y`: axe at 1280 and 375 on `/` and `/contact` with an `info` notice and again with a `storm` notice (and the pointer); 320 px and 200 % text reflow with a 240-character notice and a link; keyboard order: skip link, notice link, logo; admin sweep adds `/admin/notice` at 375.

## 9. Implementation order

1. `SiteNotice.cs`. Test 1.
2. `NoticeBar.razor`, `MainLayout`, CSS, print rule. Tests 2, 3.
3. Storm pointer in `Home.razor`, the two seeded blocks. Tests 4, 6.
4. Admin screen, nav item, dashboard line, Content filter. Test 5.
5. Accessibility tests.
6. Docs: BD section 4 (`SiteNotice` replaced by this file). Slice report.

## 10. Release notes for the owner

- **Database:** no change. Nothing to import for this slice.
- **Nothing shows until you write a notice.** Admin, Notice: type one or two sentences, choose how long it should show (Central time, at most 60 days), save. It appears at the top of every page and disappears by itself at the time you chose. "Remove notice now" takes it down immediately.
- **Storm notice:** choose the storm tone for weather closures. Once the hurricane preparedness guide is published (S7), the home page also shows a one-line link to it while a storm notice is active.
- The screen is built to be used from a phone.
- The notice is plain text with one optional link. It cannot hold formatting, images or a phone number shown as a button; put a number in the text if needed (it is your text, shown as typed).
