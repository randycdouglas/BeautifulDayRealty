# S12c. Classic quick links: the floating panel over the home hero

Date: 2026-12-09. Architect document for the implementer. Build from this. It replaces decision Q-4 and section 6 of `S12b_QUICK_LINKS_DESIGN.md` (the flat Classic band) and relaxes its section 9 rule "every selector in the block starts with `.quick-link`" by exactly one named prefix. Everything else in S12b stands.

Owner decision: on Classic, "How can we help?" must look like Signature's: a white panel that floats over the bottom of the home hero photo and the section below it (bronze top rule, small-caps heading row, hairline dividers, a short accent rule per cell, soft shadow, arrow), in Classic's fonts and colors. The owner accepts extra room at the bottom of the Classic **home** hero. No other photo-hero page may change.

What this slice delivers: a CSS-only change. The marked quick-links block in `site.css` is rewritten. **No Razor file, no content, no migration, no Signature file changes.**

## 1. Findings (checked 2026-12-09)

- `Hero.razor` already emits `hero hero--photo hero--home` for `Size == Large` with a photograph, and `Home.razor` is the only caller that passes `Large`. Every other photo hero is `hero--page`. **A home-only hook already exists; no markup change is needed.**
- `QuickLinks` is rendered by `Home.razor` only, directly after the hero. When it has no items it renders nothing. A home page without a hero photograph renders `hero hero--text` (no `hero--home`).
- Classic hero today: `min-height` 650 px (620 px up to 650 px wide), text bottom-aligned with 82 px under it (55 px on phones), `overflow: hidden`, scrim at `z-index: 1`, text at `z-index: 2`.
- `site.css` has no shadow and no alpha color except the scrim tokens. `GuardTests.Site_css_has_no_colour_literal_outside_root` forbids color literals, named colors and `color-mix(` outside `:root`, and `:root` is outside the marked block (frozen). The shadow must therefore be built from an existing token.
- Guards on the block (`ClassicGoldenTests`): whole-file length and hash (`S12bLength`/`S12bSha256`), "file minus the block is the S12 file", and "every selector in the block starts with `.quick-link`".
- `site.css` line 277 already switches every transition and animation off under `prefers-reduced-motion` (`!important`). The print block hides `.actions` and whitens `.hero--photo`.
- The working tree currently holds an unfinished header-nav change that touches many golden fixtures. See section 9.

## 2. Decisions

| # | Decision |
| --- | --- |
| O-1 | **No markup change.** The hero is addressed as `.hero--home:has(+ .quick-links)`: the Classic home photo hero, and only when the quick links panel directly follows it |
| O-2 | The hero **grows downward by the overlap** and nothing above moves: `min-height`, the text's bottom padding and a negative bottom margin all change by the same amount (56 px; 48 px on phones). The headline, lede and buttons stay at exactly today's position; the panel's top edge sits exactly where the hero ended before; 56 px more photograph shows behind the panel |
| O-3 | The overlap is created on the hero (`margin-bottom: -56px`), not on the panel. One selector prefix therefore carries the whole hero change, and a browser without `:has()` gets no extra room **and** no overlap together (the panel sits flush under the hero, still a white shadowed panel) |
| O-4 | The hero rules are wrapped in `@media screen`. Print hides the panel, so the hero must not keep the extra height and negative margin there |
| O-5 | All new CSS stays inside the existing marked block; the two marker comment lines stay byte-identical. The selector guard accepts one extra prefix, `.hero--home:has(+ .quick-links)`, and a new guard limits what those rules may declare |
| O-6 | Shadow uses the existing `--scrim-3` token (6% dark) in two layers. No new token, no edit to `:root` |
| O-7 | Classic colors: bronze top rule and cell rule, `--accent` heading and arrow, `--ink` titles in Cormorant 500, `--rule` hairlines, ivory hover. Classic's two-ring focus recipe, drawn inside the cell |
| O-8 | Classic keeps its own breakpoints (two columns from 651 px, one row from 1024 px) |

Why not a new class or a `Hero` parameter: it would change `Hero.razor` (shared with Signature through forwarded parameters), change `home.html` in the golden set, and still need a hero selector in `site.css`. `.hero--home` plus the sibling condition is already unique to the home page and also covers "no quick links" and "no photograph" without code.

## 3. The CSS

Replace everything between the two marker lines of `site.css` (markers unchanged, file line endings unchanged) with:

```css
/* Quick links (S12b): begin. The only addition since the S12 freeze; without this block the file is the frozen S12 file. */
.quick-links { position: relative; z-index: 3; padding-bottom: 32px; }
.quick-links__panel { background: var(--white); border-top: 3px solid var(--bronze); box-shadow: 0 12px 40px var(--scrim-3), 0 3px 12px var(--scrim-3); }
.quick-links__title { margin: 0; padding: 14px 22px; border-bottom: 1px solid var(--rule); font: 700 .6875rem/1.4 var(--sans); letter-spacing: .19em; text-transform: uppercase; color: var(--accent); }
.quick-links__list { list-style: none; margin: 0; padding: 0; display: grid; grid-template-columns: minmax(0, 1fr); }
.quick-link { position: relative; display: grid; grid-template-columns: minmax(0, 1fr) auto; column-gap: 16px; align-items: center; padding: 18px 22px 20px; transition: background-color .2s; }
.quick-link + .quick-link { border-top: 1px solid var(--rule); }
.quick-link::before { content: ""; display: none; width: 28px; height: 2px; margin-bottom: 16px; background: var(--bronze); transition: width .2s; }
.quick-link__link { grid-column: 1; font: 500 1.5rem/1.15 var(--serif); text-decoration: none; }
.quick-link__link::after { content: ""; position: absolute; inset: 0; }
.quick-link__text { grid-column: 1; margin: 4px 0 0; font-size: .875rem; line-height: 1.5; }
.quick-link__arrow { grid-column: 2; grid-row: 1 / span 2; font-size: 1.125rem; line-height: 1; color: var(--accent); transition: transform .2s; }
.quick-link:hover { background: var(--ivory); }
.quick-link:hover .quick-link__arrow { transform: translateX(6px); }
.quick-link__link:focus-visible { outline: none; box-shadow: none; }
.quick-link:has(.quick-link__link:focus-visible) { outline: 3px solid var(--focus); outline-offset: -5px; box-shadow: inset 0 0 0 2px var(--ink); }
@media (min-width: 40.6875rem) {
 .quick-links { padding-bottom: 40px; }
 .quick-links__title { padding: 16px 32px; }
 .quick-links__list { grid-template-columns: repeat(2, minmax(0, 1fr)); }
 .quick-link { display: flex; flex-direction: column; align-items: flex-start; padding: 26px 32px 28px; }
 .quick-link::before { display: block; }
 .quick-link + .quick-link { border-top: 0; }
 .quick-link:nth-child(even) { border-left: 1px solid var(--rule); }
 .quick-link:nth-child(n+3) { border-top: 1px solid var(--rule); }
 .quick-link:last-child:nth-child(odd) { grid-column: 1 / -1; }
 .quick-link:hover::before { width: 56px; }
 .quick-link__text { margin-top: 8px; }
 .quick-link__arrow { margin-top: auto; padding-top: 16px; }
}
@media (min-width: 64rem) {
 .quick-links__list { grid-template-columns: none; grid-auto-flow: column; grid-auto-columns: minmax(0, 1fr); }
 .quick-link { padding-inline: clamp(22px, 2.2vw, 32px); }
 .quick-link + .quick-link { border-left: 1px solid var(--rule); }
 .quick-link:nth-child(n+3) { border-top: 0; }
 .quick-link:last-child:nth-child(odd) { grid-column: auto; }
}
@media screen {
 .hero--home:has(+ .quick-links) { min-height: 668px; margin-bottom: -48px; }
 .hero--home:has(+ .quick-links) .hero__text { padding-bottom: 103px; }
}
@media screen and (min-width: 40.6875rem) {
 .hero--home:has(+ .quick-links) { min-height: 706px; margin-bottom: -56px; }
 .hero--home:has(+ .quick-links) .hero__text { padding-bottom: 138px; }
}
@media (prefers-reduced-motion: reduce) { .quick-link:hover .quick-link__arrow { transform: none; } .quick-link:hover::before { width: 28px; } }
@media print { .quick-links { display: none; } }
/* Quick links (S12b): end. */
```

Notes for the implementer:

- **The numbers are sums, not new values.** Phone: 620 + 48 = 668, 55 + 48 = 103. From 651 px: 650 + 56 = 706, 82 + 56 = 138. If a number changes, change all three of its set together (O-2).
- Specificity: `.hero--home:has(+ .quick-links)` is (0,2,0) and beats `.hero--photo` (0,1,0), including the copy of that rule inside the existing phone media query; with `.hero__text` it is (0,3,0) and beats `.hero--photo .hero__text` (0,2,0). No `!important`.
- Rule order inside the two width blocks matters (same specificity, later wins): in the 651 px block `.quick-link + .quick-link { border-top: 0; }` comes before `:nth-child(n+3)`; in the 1024 px block `:nth-child(n+3) { border-top: 0; }` removes it again.
- `z-index: 3` on the `nav` is required: the hero creates no stacking context, so its scrim (1) and text (2) would otherwise paint over the panel. The mobile menu panel (`z-index: 50`) still opens above it.
- No color literal, named color or `color-mix(`; tokens only (`--white`, `--bronze`, `--rule`, `--accent`, `--ivory`, `--ink`, `--focus`, `--scrim-3`).
- The hover underline and the per-cell top rule of S12b are gone; the hover is the ivory wash, the longer bronze rule and the arrow shift, as on Signature.
- Without a visible heading (blank `home.quick.headline`) the panel is the bronze rule and the cells; nothing else is needed.

## 4. How the hero gains room, and what cannot change

| Case | What matches | Result |
| --- | --- | --- |
| Classic home, photograph, at least one quick link | `.hero--home:has(+ .quick-links)` | Hero 56 px taller (48 px on phones) at the bottom; panel overlaps that strip |
| Classic home, photograph, no quick link (no search address, pages not live or all titles blank) | nothing | Hero exactly as today |
| Classic home, no photograph (`hero--text`) | nothing | Panel sits flush under the text intro, no overlap |
| Every other Classic page (`hero--page`, `hero--text`) | nothing: no `hero--home`, no `.quick-links` | Unchanged |
| Print | hero rules are `@media screen` | Unchanged from today |
| Browser without `:has()` | nothing | No extra room and no overlap; flush white panel |
| Signature | `site.css` is not loaded | Unchanged |

Photograph: the hero box is taller, so the cover-fitted photo is re-cropped slightly. On wide screens the scale is unchanged and the crop moves by at most the focal share of 56 px; on phones the photo is about 8% larger. The hero contrast test must be re-run (section 6).

## 5. Responsive behavior

| Width | Hero | Panel |
| --- | --- | --- |
| 390 | 48 px taller; text and buttons where they are today, 55 px of photo under the buttons, then the panel | One column of rows inside the panel: title and description left, arrow right, hairline between rows, no short bronze rule. Padding 22 px. 32 px of ivory under the panel |
| 768 | 56 px taller; 82 px of photo under the buttons | Two by two. Hairline between the columns and between the rows; bronze rule, title, description, arrow at the bottom of each cell. Padding 32 px |
| 1440 | 56 px taller (706 px minimum) | One row of up to four equal cells divided by hairlines, panel 1240 px wide and aligned with the headline's left edge. 40 px of ivory under the panel |
| 1920 | Same as 1440 (the container stays 1240 px, centered) | Same as 1440; the photo continues left and right of the panel |

- Between 1024 and about 1450 px the cell side padding narrows from 32 to 22 px so long titles wrap to two lines, not three.
- Fewer than four links: cells stay equal; at two columns an odd last cell spans the row.
- The whole cell is the target; the smallest (phone, no description) is about 60 px tall and the full panel width.
- No horizontal scrolling at 320 px: the arrow's 6 px shift stays inside the cell padding.

## 6. Contrast and focus

| Pair | Ratio | Needed |
| --- | --- | --- |
| Title and description, `--ink` #242321 on white | 15.7:1 | 4.5 |
| Title and description on hover, `--ink` on ivory #faf8f4 | 14.8:1 | 4.5 |
| Heading and arrow, `--accent` #75614e on white | 5.87:1 | 4.5 |
| Arrow on hover, `--accent` on ivory | 5.5:1 | 4.5 |
| Focus ring, `--focus` #b88947 on white | 3.1:1 | 3.0 |
| Focus inner ring, `--ink` against `--focus` | 5.0:1 | 3.0 |

- Bronze rules and `--rule` hairlines are decoration, never text and never the only sign of a control.
- Focus is Classic's recipe turned inward so the panel edge and neighbors never clip it: a 2 px ink ring at the cell edge, then the 3 px `--focus` outline inside it. The existing tests that read a 3 px outline on the cell keep passing.
- The panel is opaque, so its text never depends on the photograph. The hero text does not move, but the photo crop does: re-run `V3EvidenceTests.Hero_text_has_enough_contrast_over_the_photograph` (it already covers 1920, 1440, 768, 390 and 320). If it fails at any width, stop and report; do not touch the scrim tokens in this slice.

## 7. Reduced motion and layout-shift safety

- Reduced motion: the global rule already removes every transition. The block additionally cancels the arrow shift and the rule lengthening, so a hover changes only the background color.
- Layout shift: the extra room is static CSS on server-rendered markup. There is no script, no late class, no image-dependent size, and `:has(+ .quick-links)` is true on the first style pass because the `nav` is in the same HTML response. The hero's height is fixed by `min-height` at desktop sizes and by its text on phones, exactly as today, plus a constant.
- Font swap: the panel is in normal flow, so a swap can change its height and move what follows, as the flat band does today. It cannot move the hero or the panel's top edge.
- `FullSiteTests.Layout_shift_is_at_most_0_05…` already runs `/` at 390 and 1280 and must pass unchanged.

## 8. Golden fixtures and screenshots

- **Golden HTML: no fixture changes in this slice, not even `home.html`.** The markup is identical. Do not run `BDR_UPDATE_GOLDEN=1` for S12c; run the golden test as a check only.
- Screenshot baseline (`.local/theme-screens/`): capture `BDR_CAPTURE_LOCAL=classic`, `BDR_CAPTURE_NAME=classic-s12c`, compare with `classic-baseline`. Only the home images may differ beyond 0.1% (`home-390.png`, `home-768.png`, `home-1440.png`). View them, then copy only those over the baseline. Any other page over 0.1%: stop and report.
- Recapture the Classic Appearance card picture (`BDR_CAPTURE_THEME_PREVIEWS=1`) only if the top of the home page in it visibly changed.

## 9. Coexisting with the header-nav change in progress

The other change (Classic header: Buy, Sell, Rent, Our Team, Communities) edits shared markup, regenerates many golden fixtures and may add its own small marked block to `site.css` for a layout-shift fix. S12c is independent of it: it adds no header rule, no font and no markup. To keep the two from colliding:

1. **Land order.** Finish and commit the nav change first if possible. S12c then starts from a clean golden folder, which makes "S12c changed no fixture" checkable with `git status`. If S12c must go first, it still must not regenerate fixtures.
2. **Marked blocks.** Generalize the "minus the block" guard to a list of marked blocks (begin text, end text). The test removes every listed block and asserts the remainder is the S12 file. The nav change adds its block to the list; S12c changes nothing in the list.
3. **Whole-file pin.** Length and hash are re-pinned by each slice that edits `site.css`; whoever lands second re-pins from the merged file. Name the constants for the file state, not the slice (`CurrentLength`, `CurrentSha256`), and keep `S12Length`/`S12Sha256`.
4. **No overlap in selectors.** The nav block must not use `.quick-link` or `.hero--home`; the quick-links block must not use header or nav classes. The selector guards in section 10 enforce the second half.

## 10. Guards and tests

`ClassicGoldenTests` (edit):

1. `Site_css_is_frozen`: new length and hash (see 9.3 for naming).
2. `Site_css_without_the_quick_links_block_is_the_S12_file`: unchanged in meaning; generalized to the marked-block list (9.2). It must pass **before and after** the block is rewritten, against the same S12 constants.
3. Rename to `Every_selector_in_the_quick_links_block_starts_with_quick_link_or_is_the_home_hero_next_to_the_quick_links`: each selector starts with `.quick-link` **or** with the exact text `.hero--home:has(+ .quick-links)`.
4. New `The_home_hero_rules_in_the_block_are_screen_only_and_change_only_bottom_room`: every rule whose selector starts with `.hero--home` is inside an `@media` whose query starts with `screen`, and declares only `min-height`, `margin-bottom` and `padding-bottom`.
5. New `Only_the_home_fixture_contains_the_quick_links`: among the Classic golden fixtures, `class="quick-links"` appears in `home.html` and in no other file. This is the proof that the hero selector cannot match on another page.

Unit (`BeautifulDay.Tests`):

- Contrast theory (`ThemeUnitTests`): add `#75614e` on `#ffffff` at 5.8, `#242321` on `#ffffff` at 15.0, `#b88947` on `#ffffff` at 3.0. Keep the existing accent-on-ivory row (hover).
- `GuardTests.Site_css_has_no_colour_literal_outside_root` must pass unchanged.
- `QuickLinksTests`, `V3Tests`, `SiteNoticeTests`, `ShellTests`, `ThemeIntegrationTests`: no edit expected; all must pass.

Browser (`BeautifulDay.A11y`, Classic unless noted):

- New, at 390, 768, 1440 and 1920: the panel's top is the hero's bottom minus the overlap (48 at 390, otherwise 56; within 1 px); the bottom of `.hero--home .actions` is at least 50 px (390) or 80 px (other widths) above the panel's top; the panel's computed background is white and its `box-shadow` is not `none`; the hero's computed `min-height` is 668 or 706 px.
- New: with every quick-link title blank, the home hero's computed `min-height` is 650 px (620 px at 390) and `margin-bottom` is 0.
- New: with no home hero photograph, the panel's top is at or below the bottom of `.hero--text`.
- New: on `/buy` (or any `hero--page` route), computed `min-height`, `margin-bottom` and the text's `padding-bottom` equal today's values (340 px, 0, 40 px at 1440).
- Existing, must pass unchanged in both themes: quick links column counts (1, 2, 4) and no sideways scrolling; 44 px target and link covers the cell; tab order and 3 px outline on the cell; reduced-motion arrow `transform: none`; axe on `/` at 390, 768 and 1440; full-site focus walk; layout shift.
- Add 1920 to the quick-links sideways-scrolling check, and 320 for scrolling only.
- Extend the reduced-motion test: hovering a cell leaves `::before` width at 28 px.
- Hero contrast (section 6).
- Evidence screenshots of Classic `/` at 390, 768, 1440 and 1920 for the slice report, beside Signature at 1440 for comparison.

## 11. Build order

1. Confirm the state of the header-nav change (section 9.1). Record `git status` of the golden folder before starting.
2. Generalize guard 2 to the block list; add guards 4 and 5 and the relaxed guard 3. Run them against the current file: 2, 3 and 5 pass, 4 passes vacuously.
3. Rewrite the block in `site.css` (section 3). Guard 2 must still pass against the S12 constants. Re-pin guard 1.
4. Run the unit suite. Run the golden test as a check: zero fixture differences from S12c.
5. Add the contrast rows and the new browser tests; run the accessibility suite in both themes.
6. Hero contrast test at all five sizes.
7. Screenshot comparison (section 8); replace only the home baseline images.
8. Slice report: the new `site.css` length and hash, "no markup change, no fixture change, no migration", the golden-folder `git status`, the comparison result, the hero contrast report and the screenshots.

Nothing is committed, pushed or deployed unless the owner asks. Publishing does not change which theme is in use.

## 12. For the owner

1. The home photo shows the same area above the panel as today and continues a little further down behind it. On phones the photo is slightly more zoomed (about 8%).
2. The panel uses Classic's bronze where Signature uses gold, and Classic's dark ink for the titles where Signature uses green.
3. The wording is still edited under Content > Home page (the boxes that start with "Quick links").

## 13. Acceptance

- Classic home at 390, 768, 1440 and 1920 px shows a white panel with a bronze top rule, heading row, hairline dividers, short bronze rule per cell (from 651 px), arrows and a soft shadow, overlapping the bottom of the hero photo and the page below.
- The hero headline, lede and buttons are at the same position as before the change, with at least 55 px (phones) or 82 px of photo between the buttons and the panel.
- Every other Classic page is identical: no golden fixture changed, screenshots within 0.1%, `site.css` minus its marked blocks equals the S12 file, and the block's only non-`.quick-link` selectors are the guarded home-hero ones.
- Signature is untouched.
- Zero warnings; unit, integration and accessibility tests pass in both themes.
