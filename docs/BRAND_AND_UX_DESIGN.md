# Brand and UX design: Beautiful Day Realty

> **SUPERSEDED on 2026-12-08.** The approved creative direction is "Timeless Elegance" in `beautiful-day-handoff/DESIGN_SPEC.md`. Do not build from this file. `DESIGN_DECISIONS.md` lists each conflict and its resolution.
>
> **Replaced entirely** (use the handoff, `ARCHITECTURE.md` and `BROKERAGE_SITE_DESIGN.md` instead): section 1 (concept, positioning, voice, taglines) except the fair-housing rule noted below; all of section 2 (logo derivatives and slots, colours, typography, motifs, iconography, spacing tokens, motion, the day line); section 3 (sitemap, header, mobile action bar, footer); section 4 (every page wireframe and its copy); section 5 (quick search, shortcut chips, featured listings); section 6.1 (offers); section 8.1 and 8.4 (structured data set, title pattern); section 9 (component inventory); section 10 (change log); every mention of statistics, `/reviews`, review-profile links, haint blue, gold, Hanken Grotesk, logo recolouring or tracing.
>
> **Still in force** (restated in `BROKERAGE_SITE_DESIGN.md`, which governs if wording differs):
> - 1.4, last paragraph only: describe places and homes, never people; no school ratings or steering.
> - 6.2 form rules, where they do not contradict handoff section 8: labels above fields, "(required)" text, correct `autocomplete`, error summary with values preserved, invisible spam protection, consent line stored with the lead, UTM and source capture. The two-step valuation form and the "goes to Karly" portrait line are dropped.
> - 6.3: no pop-ups, chat widgets or forced registration; cookieless measurement.
> - 6.4 "Never" list (no invented testimonials, stock "clients", unverifiable badges).
> - 7 content compliance guardrails (Louisiana advertising rules as a launch gate, fair housing, insurance and flood wording, testimonial permission, photo permissions).
> - 8.2 NAP single source (without the seeded phone number, which is now unverified and blank) and 8.3 Google Business Profile alignment.
> - 8.5 accessibility commitments, minus the day line and mobile bar items.
> - 8.6 performance budgets as revised in `ARCHITECTURE.md` section 7.
> - 2.9 storm notice only, simplified to a plain text bar (`BROKERAGE_SITE_DESIGN.md` section 4, slice S9).
> - 12 research notes, as background reading only.

Design authority for the look, voice, structure and content of `BeautifulDay.Web`, the Beautiful Day Realty website (repository `BeautifulDayRealty`). Read that repository's `ARCHITECTURE.md` and `BROKERAGE_SITE_DESIGN.md` (BD) first. BD owns routes, data and behaviour; this file owns brand, layout, copy and conversion. Where they overlap, BD has been updated to match (section 10 lists every change).

Standing rules carried over from the architecture and not repeated on every page:

- Facts about the firm (phone, hours, statistics, license wording, response-time promises) are stored data. Blank hides the element. Nothing below authorises a hardcoded number in Razor.
- Draft copy here is **seed copy**: it goes into `ContentBlock`, `ServicePage`, `Area`, `Guide` and `Faq` rows and stays editable. Anything marked **[CONFIRM]** is a local or firm fact Karly must check before it is published.
- The site holds no MLS data. Every listing experience is a link-out to the search service.

---

## 1. Brand concept

### 1.1 The idea: "Clear skies, straight answers"

Everyone in the bayou parishes knows what a beautiful day is worth, because everyone has seen the other kind. That is the brand. "Beautiful Day" is not a greeting-card promise that nothing goes wrong; it is the feeling of the morning when the water is flat, the sky is washed clean and the porch is where you want to be. People here earn those days.

So the brand holds two things at once, and the site must show both on every major page:

1. **The beautiful day** — warmth, light, porch-and-bayou optimism, the real pleasure of living in Houma and down the bayou.
2. **The straight answer** — flood zone, elevation, insurance, roof, generator, commute. The things a national portal glosses over and a neighbour tells you over coffee.

No competitor template does the second honestly. That is the differentiator: **the sunniest brokerage in the parish is also the one that tells you the flood zone first.**

### 1.2 Positioning

- **For** buyers, sellers, relocating families and offshore/marine workers, and people who want a camp or a short stay in Terrebonne and Lafourche.
- **Who want** a local guide they can trust with the questions that actually decide a South Louisiana purchase.
- **Beautiful Day Realty is** a Houma-based boutique brokerage led by broker Karly Rodrigue.
- **That** pairs personal, unhurried service with plain-spoken local knowledge about water, weather, insurance and neighbourhoods.
- **Unlike** portals and franchise sites, it leads with people and place, not a wall of listings, and it never hides the hard parts.

Positioning line for internal use (not a tagline): *Local, warm, and honest about the water.*

### 1.3 Brand pillars

| Pillar | What it means on the site |
| --- | --- |
| Bright | A light, warm page framed in the logo's black and silver; real photographs taken in good morning or late light carry the colour. Elegant, never gloomy, never a "dark" website |
| Rooted | Bayou names, parish names, festivals, food, shift schedules. Place-specific copy that could not be pasted onto a site in another state |
| Straight | Flood, insurance and hurricane guides are first-class navigation, not buried. Sources are linked. We say "ask your insurance agent" when that is the true answer |
| Personal | Karly and the agents appear by name and face. Forms say who will answer. No chatbot, no pop-ups |
| Heirloom | The logo's skeleton key sets the manner: classic, well made, handed over with care. Refined serif type, fine lines, generous space. The key is the promise ("the key to your beautiful day"); the guides are how it is kept |

### 1.4 Voice and tone

Voice: a knowledgeable neighbour on the porch. Warm, direct, a little dry. Short sentences. Second person.

| Do | Don't |
| --- | --- |
| "Check the flood zone before you fall in love with the kitchen." | "Navigate your real estate journey with confidence." |
| "We'll tell you what we know and who to call for the rest." | "Your trusted partner in luxury living." |
| Use local names: Bayou Terrebonne, the Intracoastal, down the bayou, the parish | Fake dialect, "cher", "laissez les bons temps rouler", crawfish clip-art |
| Plain numbers only when Karly has supplied them | Superlatives ("#1", "top agent", "best") or any unapproved statistic |
| Say what happens next after every form | "Submit" buttons, "Someone will be in touch" |

Tone shifts by context:

- **Marketing pages:** bright and brief.
- **Guides (flood, insurance, hurricane):** calm, exact, sourced, never alarmist. No jokes.
- **Storm mode (section 2.9):** the cheer switches off entirely. Practical, short, human.
- **Forms and errors:** kind and specific ("We need an email or a phone number so we can reply").

Fair-housing guardrail on voice: describe **places and homes, never people**. No "family-friendly", "safe", "exclusive", "good schools", or any description of who lives somewhere. Schools are covered by linking official sources and saying how to verify an attendance zone. This rule applies to every area page and is a review item for all admin-entered copy.

### 1.5 Taglines

1. **"It's a beautiful day to come home."** — recommended.
2. "The key to your beautiful day."
3. "Clear skies. Straight answers."
4. "Home, down the bayou."
5. "Find your place in the sun, on solid ground."

**Recommendation:** use (1) as the primary tagline everywhere the brand is introduced (hero, footer, social cards). It turns the firm's name into an invitation, works for all four services (buying, selling toward the next home, relocating, a stay), and is plain enough to say out loud. Use (2) as the **sign-off**: it belongs beside the key mark (closing band, thanks pages, footer, the back of a business card) and nowhere else. As a headline it is too close to the "key to your dream home" line every agent has used; paired with Karly's actual key it is exactly right. Use (3) as the **proof line**: the label on the flood/insurance/hurricane resource band and guide pages, where the brand's second half lives. Do not use (5); "solid ground" is a promise nobody in a coastal parish can make.

Descriptor that accompanies the name in titles and schema: *Houma and bayou-parish real estate.*

---

## 2. Visual system

### 2.1 The logo is the client's, and the system is built on it

Karly's existing logo is the brand's anchor. **We do not design a new one.** Source file: `assets/brand/bdr-logo-original.jpg` (2048 x 990 JPG).

What it is: an ornate silver skeleton key (a double-loop bow with a four-point diamond cut-out; a turned collar; a long shaft; a bit cut in the shape of a small house) above "Beautiful Day" in a flowing monoline hand script in mid-gray, with "REALTY, LLC" beneath in bold, wide-tracked sans capitals. Entirely monochrome: black ground, silver (about `#C8C8C8`), gray (about `#8A8A8A`).

What it gives the system:

| Logo element | Becomes |
| --- | --- |
| Black ground, silver and gray | The palette's spine: onyx bands, silver detail, a light warm page between them |
| The key | The standalone mark (favicon, compact header, social avatar) and the line "The key to your beautiful day" |
| The diamond in the key's bow | The "day star": a four-point glint used as the divider ornament and list marker. It reads as a key detail and as morning light, which joins the logo to the name |
| The house in the key's bit | A small home glyph for listing and home-related UI |
| The hand script | The site's only script. No other script or handwriting font appears anywhere; the type system is chosen to sit quietly beside it |
| The wide-tracked caps | The eyebrow/label style: bold sans capitals, generous tracking |

**What is wrong with the file as supplied, and the plan:**

The JPG is a lossy raster with the artwork fused to a black rectangle. It **cannot be placed on a light section as-is** (it would show as a black box), it cannot be recoloured, it has compression fringing, and it will not scale cleanly for print or for a 16 px favicon. Three steps:

1. **Interim production set, derived from the JPG without redrawing** (do before slice B1). Because the artwork is monochrome on black, converting luminance to transparency gives a clean knockout:
   - `bdr-logo-on-dark.png`: the original silver and gray tones on a transparent ground, for the onyx header and footer. Looks identical to the original on black, without the box.
   - `bdr-logo-on-light.png`: the same alpha mask filled with a single Onyx tone, for ivory and white sections, documents and email.
   - `bdr-key-on-dark.png` and `bdr-key-on-light.png`: the key cropped out alone.
   - Each exported at 2x of its largest display size, plus WebP. Stored in `assets/brand/` and uploaded to the logo slots.
2. **Vector recreation** (in parallel; replaces the interim set when approved):
   - **Trace/recreate the key as SVG by hand.** It is geometric (two rings, the diamond, collar beads, shaft, house bit) and redraws cleanly as a few paths: `bdr-key.svg`, single colour, `currentColor`.
   - The **script wordmark is not re-set in a look-alike font.** If Karly or her designer can supply the original vector or name the typeface, use that. Otherwise auto-trace the script from the 2048 px source and clean the curves. "REALTY, LLC" is traced the same way unless its font is identified.
   - Deliverables: stacked logo (as supplied) in silver-on-dark and onyx-on-light; the key alone; a favicon set.
3. **Ask Karly for the originals** (section 11): vector file (AI, EPS, SVG or PDF), the designer's name, the font names, confirmation that she owns the rights to the artwork, and approval of two things that do not exist yet: the **light-background version** (all one dark tone) and **the key used on its own**.

Logo versions and where each is used:

| Version | Use |
| --- | --- |
| Stacked logo, silver on onyx (the original) | Header on every page; footer; Open Graph image; social avatar on an onyx square |
| Stacked logo, onyx on light | Print stylesheet footer on guides, email acknowledgements, any light document. Not used in the site chrome, which stays on black where the logo is at its best |
| Key alone, silver on onyx | Sticky navigation row (home link), mobile header when space is short, closing band beside the sign-off line |
| Favicon | The key rotated 45 degrees, silver on an onyx rounded square (32, 48, 180, 192, 512 px). At 16 px: the bow alone (double loop and diamond). Static files in `wwwroot`, produced with the vector set |

Slot rules:

| Aspect | Rule |
| --- | --- |
| Settings | `SiteSettings.LogoMedia` (for dark bands: the header and footer), `LogoOnLightMedia` (print and email), `LogoMarkMedia` (the key alone). SVG is accepted for these three slots only and is sanitised (BD section 4). All three are seeded from `assets/brand/` |
| Header slot, desktop | Centred in an onyx band 128 px high; logo box 92 px high (about 190 px wide at the logo's 2.07:1 ratio). Clear space of at least the height of the "REALTY, LLC" line on all sides |
| Header slot, mobile | Left-aligned in a 72 px onyx bar; logo box 52 px high (about 108 px wide) |
| Footer slot | Box 110 px high on the onyx footer |
| Minimum size | Never render the stacked logo under 48 px high; below that, use the key alone |
| Never | Recolour it outside the two approved versions, place the silver version on anything lighter than Charcoal, place the black-box JPG on a light section, stretch, outline, add effects, animate, set the name in another script, or crop the key's bow or bit |
| Dimensions | Explicit `width` and `height` so there is no layout shift |
| Alt text | "Beautiful Day Realty, LLC"; the home link has `aria-label="Beautiful Day Realty, home"` |
| Fallback | If no logo media is set, the display name in Cormorant Garamond 600 with "REALTY, LLC" beneath in tracked caps. Plain typesetting for a broken configuration, not a logo |

The logo's mid-gray script on black measures about 5.7:1, and the silver key 11.8:1; logotypes are exempt from contrast rules, but both pass anyway. The mid-gray on ivory would be 3.25:1, which is why the light version is all Onyx.

### 2.2 Colour: onyx, silver and daylight

The logo is night-and-silver. The firm's name is day. The system reconciles them: **black and silver frame the page; warm daylight fills it.** Header and footer are onyx, where the logo belongs. Everything between is warm ivory and white, with photography supplying the colour. One restrained warm accent stands for the day itself.

| Token | Name | Hex | Use |
| --- | --- | --- | --- |
| `--bd-black` | Onyx | `#0A0A0A` | Header, footer and feature bands; primary buttons; the logo's ground |
| `--bd-ink` | Charcoal | `#1C1C1E` | Body text and headings on light surfaces |
| `--bd-black-hover` | Soft Black | `#2B2B2E` | Hover/pressed for onyx buttons; hairlines on dark bands |
| `--bd-bg` | Daylight Ivory | `#FAF8F4` | Page background |
| `--bd-surface` | White | `#FFFFFF` | Cards, form fields |
| `--bd-surface-2` | Linen | `#F0EDE6` | Alternate bands, quiet panels |
| `--bd-tint` | Haint Blue | `#D9E8E6` | The "straight answers" colour: guide bands, practical callouts. The pale blue-green of a South Louisiana porch ceiling; cool, so it sits naturally with silver |
| `--bd-muted` | Graphite | `#5C5C60` | Secondary text, captions, meta on light surfaces |
| `--bd-silver` | Key Silver | `#C8C8C8` | The logo's silver. Text, icons and rules **on dark bands only** |
| `--bd-pewter` | Pewter | `#8A8A8A` | The logo's gray. Secondary text **on dark bands only** |
| `--bd-border` | Mist | `#DDDAD3` | Decorative dividers and card edges on light |
| `--bd-control` | Steel | `#7D7D82` | Input and control borders (needs 3:1) |
| `--bd-accent` | Daybreak Gold | `#D4B26A` | The day: the day star, the one highlight button (with Onyx text), focus ring and link hover on dark bands, thin accents |
| `--bd-accent-hover` | Deep Daybreak | `#C29F52` | Hover/pressed for the highlight button |
| `--bd-accent-ink` | Antique Brass | `#7A5A17` | The accent when it must be text on a light surface (eyebrows, small emphasis) |
| `--bd-error` | Brick | `#A12B1E` | Error text and borders on light; storm-notice edge |
| `--bd-error-on-dark` | Pale Brick | `#F2A99F` | Error text on dark |
| `--bd-success` | Marsh Green | `#1F6B43` | Success text |

Proportions on a typical page: about 65% ivory and white, 20% onyx and charcoal, 8% linen, 4% haint blue, 3% gold. The site must read as a bright page framed in black, never as a dark website. Daybreak Gold appears at most once per viewport as a filled shape.

**Why a gold accent beside a silver logo.** Pure black and silver alone reads as a night-time brand (jeweller, limousine, funeral home) and fights the name. A single muted, matte champagne-gold, never glossy, never a gradient, is the classic companion to black and silver, is the colour an old key actually is, and gives the "day" somewhere to live. It is kept away from the logo itself: gold never touches or tints the logo, and never sits inside its clear space. **If Karly prefers no gold,** the fallback is defined: remove `--bd-accent` fills, use Onyx for the highlight button, and use Bayou Teal `#1F4F57` (8.55:1 on ivory, 7.19:1 on haint blue) as the eyebrow and link-accent colour, so the only colour on the site is the haint-blue family. Both options are within the system; gold is the recommendation.

**Contrast (WCAG relative luminance, computed):**

| Foreground on background | Ratio | Result |
| --- | --- | --- |
| Charcoal on Daylight Ivory | 16.04 | AAA |
| Charcoal on White | 17.01 | AAA |
| Charcoal on Linen | 14.55 | AAA |
| Charcoal on Haint Blue | 13.48 | AAA |
| White on Onyx (button, band) | 19.80 | AAA |
| Daylight Ivory on Onyx | 18.67 | AAA |
| White on Soft Black (hover) | 14.12 | AAA |
| Key Silver on Onyx | 11.83 | AAA |
| Pewter on Onyx | 5.73 | AA |
| Daybreak Gold on Onyx | 9.78 | AAA |
| Daybreak Gold on Charcoal | 8.41 | AAA |
| Haint Blue on Onyx | 15.68 | AAA |
| Onyx on Daybreak Gold (highlight button) | 9.78 | AAA |
| Onyx on Deep Daybreak (hover) | 7.90 | AAA |
| Graphite on Ivory / White | 6.28 / 6.66 | AA |
| Graphite on Linen | 5.69 | AA |
| Graphite on Haint Blue | 5.27 | AA |
| Antique Brass on Ivory / White / Linen | 6.00 / 6.36 / 5.44 | AA |
| Brick on Ivory / White | 6.88 / 7.29 | AA |
| Pale Brick on Onyx | 10.32 | AAA |
| Marsh Green on Ivory | 6.11 | AA |
| Steel (control border) on Ivory / White / Linen | 3.86 / 4.10 / 3.50 | Passes 3:1 non-text |

Forbidden pairs (fail): Key Silver or Pewter as text on any light surface (1.58 and 3.25 on ivory); Daybreak Gold as text or as a thin meaningful line on light (1.91); Mist as the only boundary of an input (1.32); white text on Daybreak Gold; Pewter for body-size text on dark where Key Silver will do. Silver and gold on light surfaces are decoration only.

Text never sits directly on a photograph. Hero text sits on a solid ivory or onyx panel beside or overlapping the image, so contrast never depends on the photo.

How this maps to `BrandPalette`: `BrandBackground`, `BrandText`, `BrandPrimary` in `SiteSettings` seed to Daylight Ivory, Charcoal and Onyx and stay admin-editable with contrast enforcement. All other tokens are fixed in `tokens.css` and change only by a design revision. There is no dark mode in v1; the page is light by design.

**Confirmation step:** these values were taken from the supplied JPG. When the vector original arrives, sample its exact silver and gray, update `--bd-silver` and `--bd-pewter` to match, re-run this table, and have Karly sign off on one home-page screenshot.

### 2.3 Typography

The logo already has a script and a bold tracked sans. The type system adds one refined serif and one quiet sans, and **no script**. Both are SIL Open Font License, self-hosted as WOFF2 from `wwwroot/fonts`; no Google Fonts request, no CDN (the CSP is self-only).

| Role | Family | Files shipped | Why |
| --- | --- | --- | --- |
| Display (h1 to h3, pull quotes, large figures) | **Cormorant Garamond** | 500 roman, 600 roman, 500 italic; Latin subset | A high-contrast, old-style serif with the same heirloom character as the key. Upright and calm beside the flowing script, so the two never compete. Its italic is the site's "spoken" voice for the tagline and quotes |
| Text and UI (body, nav, forms, buttons, eyebrows) | **Hanken Grotesk** | One variable file, weights 400 to 700; Latin subset | A clean, slightly warm grotesque that stays legible at 16 to 18 px on phones. Set in bold capitals with wide tracking it echoes the logo's "REALTY, LLC" line without imitating it |

Fallback stacks, with metric-adjusted `@font-face` fallbacks (`size-adjust`, `ascent-override`) so the swap causes no layout shift:

- Display: `"Cormorant Garamond", "Iowan Old Style", "Palatino Linotype", Garamond, Georgia, serif`
- Text: `"Hanken Grotesk", "Segoe UI", system-ui, -apple-system, Roboto, Arial, sans-serif`

Loading: `font-display: swap`; preload only Cormorant Garamond 600 and the Hanken Grotesk variable file. Total font budget 120 KB.

Type scale (fluid with `clamp()`). Cormorant has a small x-height, so display sizes are set larger than a typical scale and it is never used small:

| Token | Size | Face / weight | Line height | Use |
| --- | --- | --- | --- | --- |
| `--t-display` | clamp(2.75rem, 6.5vw, 5rem) | Cormorant 600 | 1.02 | Home hero only |
| `--t-h1` | clamp(2.25rem, 5vw, 3.75rem) | Cormorant 600 | 1.08 | Page titles |
| `--t-h2` | clamp(1.875rem, 3.4vw, 2.625rem) | Cormorant 600 | 1.12 | Section heads |
| `--t-h3` | 1.5rem | Cormorant 600 | 1.2 | Card titles |
| `--t-quote` | clamp(1.5rem, 2.6vw, 2rem) | Cormorant 500 italic | 1.3 | Tagline, pull quotes |
| `--t-lead` | clamp(1.125rem, 1.6vw, 1.3125rem) | Hanken 400 | 1.55 | Intro paragraphs |
| `--t-body` | 1.0625rem (17 px) | Hanken 400 | 1.65 | Body |
| `--t-small` | 0.9375rem | Hanken 400 | 1.5 | Captions, meta |
| `--t-eyebrow` | 0.8125rem | Hanken 700, uppercase, 0.2em tracking | 1.2 | Section labels (the "REALTY, LLC" echo) |

Rules: Cormorant never below 22 px and never for body copy, form labels or buttons; body measure 60 to 72 characters; headings in sentence case; lining tabular numerals in tables and stats; never justify; minimum text size 15 px. Check Cormorant's thin strokes on a low-resolution Windows display during B1; if hairlines break up at h3 size, raise h3 to weight 700 or set h3 in Hanken 600. No font other than these two appears on the site; the script exists only inside the logo artwork.

### 2.4 Signature motifs

Four devices, all drawn from the logo, used consistently and nowhere else.

1. **The key rule.** Section dividers are a hairline (Mist on light, Soft Black on dark) broken at its centre by the **day star**, the four-point diamond from the key's bow, 12 px, Charcoal on light and Daybreak Gold on dark. One inline SVG, `aria-hidden`. It replaces every generic `<hr>`. The day star is also the marker for checklists and the eyebrow prefix.
2. **The doorway arch.** Portrait and feature photographs are masked with a full-round top (`border-radius: 999px 999px var(--r-md) var(--r-md)`): a doorway, the thing a key opens. Used for the hero image, agent portraits and community cards. Landscape photos in guides stay rectangular.
3. **The haint-blue band.** Anything that is a straight answer (flood, insurance, hurricane, "what to check") sits on Haint Blue. Visitors learn that blue means practical. Marketing sections never use it.
4. **The key sign-off.** The key mark alone, with the line "The key to your beautiful day." in Cormorant italic, closes the page in the closing band and on thanks pages. It appears once per page.

Restraint rules: the key is a signature, not wallpaper. No repeating key patterns, no watermark keys behind text, no key bullet points, no clip-art keys other than the logo's own, no skeleton-key stock photos. Onyx bands are limited to the header, the footer and at most one feature band per page.

### 2.5 Photography and art direction

Because the brand itself is monochrome, **photography carries all the colour and all the warmth.** The frame is black and silver; the pictures are the beautiful day. This makes real local photography more important here than on most sites. Stock skylines and staged handshake photos are banned.

- **Light:** early morning or the last hour of the day. Warm, low sun; long shadows; reflections on still water. Overcast is acceptable for architecture, never for heroes.
- **Subjects, in priority order:** (1) real streets and homes in Houma, Bayou Cane, Thibodaux: raised cottages, Acadian-style houses, brick ranches under live oaks, porches and porch swings, front doors; (2) water: Bayou Terrebonne, the Intracoastal, boats at a dock, a camp on pilings; (3) downtown Houma and downtown Thibodaux storefronts, the courthouse square, Nicholls State; (4) Karly and the agents on location, outdoors, natural posture; (5) small true details: a boiled-seafood table, a shrimp boat, a Mardi Gras ladder; and one or two honest **key moments**: real house keys in a real hand at a real front door.
- **Composition:** horizon low in the frame so there is sky. Leave calm space on one side for cropping. Portraits framed with headroom for the arch crop.
- **Colour treatment:** natural, slightly warm white balance, gentle contrast, true blacks so photos sit well against onyx. No heavy HDR, no teal-and-orange grading, no vignettes. Black-and-white is allowed for agent portraits only if every portrait is treated the same way; otherwise colour throughout.
- **People and privacy:** recognisable people only with a signed release. No photos of children's faces. No client homes without written permission. No drone shots that show a private back yard in detail.
- **Fair housing:** imagery shows homes and places, with a natural range of people when people appear; never imply who a neighbourhood is "for".
- **Honesty:** no storm-damage imagery as marketing, and no implication that an area does not flood. Elevated homes are shown as the normal, attractive thing they are.
- **Until real photos exist:** the illustrative fallback is a single fine-line drawing in the manner of the key (even stroke, silver on onyx or charcoal on ivory): a low bayou horizon, a tree line, a raised cottage, and the day star as the rising sun in Daybreak Gold. One inline SVG, used for the hero and for any community without a photo. On-brand, weightless, and far better than stock. No AI-generated photographs presented as real places.
- **Technical:** originals at least 2400 px on the long edge; the server produces WebP derivatives at 480/800/1200/1600/2000 px (BD section 4); every image has alt text entered in admin, or is marked decorative; the hero uses `fetchpriority="high"`, everything else `loading="lazy"` with width and height set.

Shot list for Karly is in section 11.

### 2.6 Iconography

- One set: **Phosphor Icons, "light" weight** (MIT), copied as individual inline SVGs into a single Razor `Icon` component. The fine, even stroke matches the monoline script and the key's line quality. No icon font, no sprite request.
- 24 px grid, `currentColor`. Icons support labels; they never replace them (exceptions: social links and close buttons, which carry `aria-label`).
- Brand glyphs taken from the logo, redrawn on the same grid: the **day star** (diamond), the **house** from the key's bit, the **key** itself (sign-off and favicon only).
- Custom local glyphs for guides and community pages, same stroke: raised house on piers, elevation marker, water level, hurricane symbol, generator, boat/camp, live oak, hard hat (offshore). The fleur-de-lis is **not** used (a cliche, and it reads New Orleans, not Houma).
- Service icons on the home page: door (buy), sign-post (sell), map pin (relocate), sun over water (stay).
- Equal Housing Opportunity mark in the footer, official artwork in Key Silver, minimum 24 px high. REALTOR(R) mark only if Karly confirms membership (section 11).

### 2.7 Spacing, radius, shadow, layout tokens

| Group | Tokens |
| --- | --- |
| Space (4 px base) | `--s-1` 4, `--s-2` 8, `--s-3` 12, `--s-4` 16, `--s-5` 24, `--s-6` 32, `--s-7` 48, `--s-8` 64, `--s-9` 96, `--s-10` 128 |
| Section rhythm | Vertical padding `clamp(56px, 9vw, 128px)`: generous, unhurried; between heading and content `--s-5`; card grid gap `--s-5` |
| Radius (restrained; the arch is the only large curve) | `--r-sm` 2 (buttons, inputs), `--r-md` 6 (cards, images), `--r-lg` 12 (feature panels), `--r-pill` 999 (chips only), `--r-arch` 999px 999px 6px 6px |
| Shadow (neutral, soft) | `--sh-1` `0 1px 2px rgb(10 10 10 / .05), 0 2px 10px rgb(10 10 10 / .06)` (cards at rest); `--sh-2` `0 6px 16px rgb(10 10 10 / .08), 0 20px 48px rgb(10 10 10 / .10)` (hover, search panel, mobile bar). No shadows on dark bands |
| Borders | 1 px Mist decorative; 1.5 px Steel on controls; 2 px Charcoal on selected chips; 1 px Soft Black hairlines on onyx |
| Container | Max width 1200 px; text column 720 px; gutters 20 px mobile, 32 px tablet, 48 px desktop |
| Grid | 4 columns mobile, 8 tablet, 12 desktop |
| Breakpoints | 600, 900, 1200 px (min-width, mobile first) |
| Targets | Every interactive target at least 44 x 44 px (exceeds the WCAG 2.2 AA minimum of 24) |
| Focus | 3 px solid Charcoal outline with 2 px offset on light surfaces; 3 px Daybreak Gold on dark bands. Never removed |

Buttons: 48 px high, near-square corners (`--r-sm`), Hanken Grotesk 600, sentence case, 0.02em tracking. **Primary:** Onyx fill, white text (on dark bands: Ivory fill, Onyx text). **Secondary:** transparent, 1.5 px Charcoal border, Charcoal text (on dark: Key Silver border and text). **Highlight:** Daybreak Gold fill, Onyx text; at most one per page, reserved for that page's highest-value action. **Quiet:** text link with underline and arrow. Labels are verbs with an object ("Search homes", "Get my home's value", "Send my question").

Links in body text: Charcoal, 1 px underline offset 3 px; on hover the underline thickens to 2 px. On dark bands: Ivory text, underline turning Daybreak Gold on hover.

### 2.8 Motion

Principle: *a key turning: quiet, precise, then the door is open.* Motion confirms and orients; it never performs.

- Durations 150 ms (hover, focus, chips), 250 ms (menus, accordions), 400 ms maximum (section reveals). Easing `cubic-bezier(.2, .7, .2, 1)`. Only `opacity`, `transform` and `clip-path` are animated.
- **Page transitions:** cross-document View Transitions via CSS (`@view-transition { navigation: auto; }`), a 200 ms cross-fade. Progressive enhancement; no JavaScript; unsupported browsers simply navigate.
- **Reveal on scroll:** sections rise 12 px and fade in once, using CSS scroll-driven animation (`animation-timeline: view()`) inside an `@supports` block. No IntersectionObserver script. Content is fully visible without it.
- **The one flourish, "the door opens":** on first paint of the home hero, the arch-masked photograph is revealed from its centre line outward over 700 ms, like light through an opening door, while the day star in the hero eyebrow fades up in gold. Once. Never loops. The logo itself is never animated.
- **Hover:** cards lift 2 px with `--sh-2`; images scale 1.02 inside their mask; link arrows slide 4 px.
- **Reduced motion:** everything above sits inside `@media (prefers-reduced-motion: no-preference)`. With reduced motion requested there are no transforms, no view transitions, no reveal and no door flourish; only instant colour changes remain. This is an acceptance criterion.
- No autoplay video, no self-advancing carousels, no parallax, no scroll-jacking, no animated counters, no shimmering metallic effects.

### 2.9 Two living details (the part a template cannot do)

**The day line.** In the header's top row, a short line in Key Silver reads, by Houma local time, "Good morning from Houma", "Good afternoon from Houma" or "Good evening from Houma". It is computed server-side from `America/Chicago`, so there is no script and no flash. It makes no claim about the weather. Admin can turn it off.

**Storm mode.** A brokerage named Beautiful Day, in a hurricane parish, must know when to stop smiling. `SiteNotice` (BD section 4) gives Karly a one-field switch: a notice text, an optional link, a tone (`Info` or `Storm`) and an expiry. In `Storm` tone the day line is replaced by a full-width bar above the header (Linen ground, Charcoal text, a 4 px Brick left edge) carrying her message ("Our office is closed for Hurricane ___. We are checking on clients as we can. Storm resources"), the hero flourish is suppressed, and the home page promotes the hurricane guide above the fold. The notice expires automatically so a stale storm banner never lingers. This is the single most locally credible feature on the site and costs one settings row.

---

## 3. Sitemap and navigation

```text
/                                   Home
/buy                                Buy (quick search, shortcuts, showing request)
/sell                               Sell
/sell/home-value                    Home valuation request   (short alias /home-value → 301)
/relocation                         Relocating to Houma guide + relocation packet request
/vacation-rentals                   Vacation and short-term rentals (stay / own)
/areas                              Communities index
/areas/{slug}                       Community pages: houma, bayou-cane, west-end, thibodaux
                                    Parish pages: terrebonne-parish, lafourche-parish
/resources                          Guides index ("Clear skies, straight answers")
/resources/{slug}                   Guide: flood zones, flood insurance, homeowners insurance,
                                    hurricane readiness, buyer guide, seller guide, closing in Louisiana
/resources/market-notes             Market notes list (optional; appears only when one is published)
/about                              The firm and Karly
/agents                             Agent roster
/agents/{slug}                      Agent profile + contact form
/reviews                            Client words (appears only when there is something to show)
/contact                            Contact
/privacy, /terms, /accessibility    Legal and accessibility statement
/thanks/{kind}                      Post-submit confirmations
/go/search                          Redirect endpoint to the listing search (not a page)
/sitemap.xml, /robots.txt, /healthz
```

**Header (desktop):** two onyx rows. **Row 1** (128 px, scrolls away): the day line at left in Key Silver, the stacked logo centred, the phone as a text link at right (when filled). **Row 2** (56 px, `position: sticky`, hairline above): the key mark at far left as the home link; nav centred, **Buy · Sell · Relocate · Rentals · Communities · Guides · About**, in Hanken Grotesk 600 with the current page marked by a Daybreak Gold underline and `aria-current`; the **Search homes** button at far right (Ivory fill on onyx; when `SearchBaseUrl` is set). The sticky row needs no script. Contact is reached from the phone link, the About page, every page's closing band and the footer.

**Header (mobile):** one sticky onyx bar, 72 px: stacked logo at left (52 px high), **Search** button, menu button. The menu is a `<details>`-based full-height panel (works without JavaScript) listing all sections plus Contact, Reviews (when present), phone and email.

**Mobile action bar:** a fixed bottom bar, 56 px, with up to three actions: **Call** (when phone is filled), **Text** (when `TextNumber` is filled), **Search homes** (when configured). It hides while a form field has focus and on `/thanks`. It never covers the focused element (WCAG 2.2 "Focus not obscured"): pages have matching bottom padding and `scroll-padding-bottom`.

**Footer (onyx band):** logo slot and the tagline in Cormorant italic; NAP block (the single canonical component, section 8.2); hours; column of services; column of communities; column of guides; social links; Equal Housing Opportunity mark; license line; brokerage disclosure line; privacy, terms, accessibility links; "Search homes" link.

**Breadcrumbs** on every page below the top level, with `BreadcrumbList` markup.

---

## 4. Page-by-page wireframes

Notation: sections are in order top to bottom. **H** headline, **S** subhead/copy, **CTA** call to action. Every page ends with the shared **Closing band** (4.15) unless stated.

### 4.1 Home `/`

Job: say who this is and where, in three seconds; route each of the four audiences; prove the "straight answers" promise; get a search or a conversation started.

1. **Day line / notice bar** (section 2.9).
2. **Hero.** Split layout: left, a Daylight Ivory panel; right, the arch-masked hero photograph (or the illustrated bayou morning until a photo is supplied). On mobile the image is first, 56vh maximum, panel overlapping its bottom edge by 32 px.
   - Eyebrow: "Houma and the bayou parishes"
   - **H:** "It's a beautiful day to come home."
   - **S:** "Beautiful Day Realty helps people buy, sell and settle in Terrebonne and Lafourche, with straight answers about the things that matter down here."
   - **Quick search** (when search is configured): one row, three fields and a button: *Where* (text; placeholder "City, ZIP or neighbourhood"), *Price up to* (select), *Beds* (select), **Search homes**. GET to `/go/search`. Below it, a row of shortcut chips: "Houma", "Bayou Cane", "Thibodaux", "Under $200k" and "On the water" (from `SearchShortcut`, section 5).
   - Without search configured: **CTA primary** "Talk with Karly" → `/contact`; **CTA secondary** "See how we help" → services.
3. **Four doors.** Four equal cards, each icon + head + one line + link:
   - **Buy** — "Find the house, then check the things that matter here: elevation, flood zone, roof, insurance." → "Start buying"
   - **Sell** — "Price it right, show it at its best, and have your paperwork ready before buyers ask." → "Get my home's value" (Highlight button; the only one on the page)
   - **Relocate** — "New to Houma? Here is how the place actually works, from the parish line to your commute." → "Read the Houma guide"
   - **Stay or own a rental** — "A camp for the weekend, or help with one you own." → "Vacation rentals"
4. **Straight answers band** (Haint Blue). Eyebrow "Clear skies. Straight answers."
   - **H:** "Before you fall for the kitchen, check the flood zone."
   - **S:** "Buying in South Louisiana comes with a few questions you won't find on a national website. We wrote the answers down."
   - Three guide cards: "Flood zones and elevation certificates, in plain English", "What insurance really costs to ask about", "Hurricane-ready: what to look for in a house". **CTA:** "All guides" → `/resources`.
5. **Communities.** **H:** "Find your side of the bayou." Arch-masked cards for Houma, Bayou Cane, West End, Thibodaux (photo, name, parish, one line), then two text links "Terrebonne Parish" and "Lafourche Parish". Each card → `/areas/{slug}`. **CTA:** "See all communities".
6. **Our listings** (only when `FeaturedListing` rows are live, or when search is configured). **H:** "Homes we're representing right now." Up to three featured cards (photo, short headline, city, price text, "View listing" link-out), then **CTA** "See all our listings" → search with `ours=1`. With no featured rows the section collapses to a single line and that CTA. With no search configured it is absent.
7. **Meet Karly.** Arch portrait left, copy right.
   - **H:** "Hi, I'm Karly."
   - **S (seed, to be replaced by her own words):** "I'm the broker at Beautiful Day Realty. I'll walk you through every step, and I'll tell you what I'd want to know if it were my own move."
   - **CTA:** "More about Karly" → `/about`; secondary "Meet the agents" → `/agents`.
8. **Stats band** (only when a `Stat` is published). Linen band, up to four figures in Cormorant Garamond. No animation.
9. **Client words** (only when a testimonial is published). One large pull quote in Cormorant italic with attribution and source, plus "Read more" → `/reviews`, plus "See our reviews on Google" when that URL is set.
10. **Relocation strip.** Onyx feature band (the page's one dark band) with an arch photo. **H:** "Moving here for work?" **S:** "Tell us where you're coming from and when. We'll put together a relocation packet for your move." **CTA:** "Request my relocation packet" → `/relocation#packet`.
11. **Closing band.**

### 4.2 Buy `/buy`

1. **Hero** (compact). **H:** "Buy a home you'll love on a good day and trust on a bad one." **S:** "We help you find it, and we help you check it: elevation, flood history, roof, insurance, the works."
2. **Quick search panel** (when configured), full form: Where, Min price, Max price, Beds, **Search homes**. Shortcut chips in three labelled groups: *By community* (one per published area), *By price* (Under $200k, $200k–$350k, $350k–$500k, $500k and up), *By lifestyle* (On the water, Camps, New construction, Land and lots). **[CONFIRM]** price bands suit the local market; they are admin-editable rows.
3. **How buying works here** — five numbered steps, one line each: (1) Talk first, (2) Get pre-approved and get insurance quotes early, (3) Tour homes, (4) Offer, inspect, and check flood and wind details during your inspection window, (5) Close at the title company. Link "Read the full buyer guide" → `/resources/buying-a-home-in-south-louisiana`.
4. **Bayou-smart checklist** (Haint Blue band). **H:** "Five things we check on every house." Flood zone and base flood elevation; whether there's an elevation certificate; roof age and type; flood and homeowners insurance quotes *before* the offer is firm; past flood claims and the seller's disclosures. Each links to its guide.
5. **Request a showing** `#showing`. **H:** "See one in person." **S:** "Found a house online? Send us the address or MLS number and a couple of times that work. Working a hitch offshore? Tell us your rotation and we'll plan around it, video tours included." Form: name, email or phone, address or MLS number or link, preferred times (free text), message. **CTA:** "Request this showing".
6. **FAQ** (from `Faq`, page key `buy`): "Do I need flood insurance?", "What's an elevation certificate and who pays for one?", "How much do I need for closing costs?", "Can I buy while I'm offshore?", "Can I take over the seller's flood policy?" Answers are short, link to guides, and are seeded unpublished pending Karly's review.
7. **Closing band**, primary CTA "Talk with an agent".

### 4.3 Sell `/sell`

1. **Hero.** **H:** "Sell on a beautiful day. Be ready for any other kind." **S:** "The right price, honest photos, and a folder of answers buyers and their insurers will ask for." **CTA (Highlight):** "Get my home's value" → `/sell/home-value`.
2. **How we sell your home** — four steps: Walk-through and pricing; Prep and photography; Market and show; Negotiate and close. One sentence each. No promises of time-to-sell or price.
3. **The bayou-ready folder** (Haint Blue). **H:** "Have these ready and your sale goes smoother." Elevation certificate (if you have one); current flood policy declarations page; roof age and any permit or FORTIFIED certificate; generator make and service records; termite contract; past flood or wind claims; utility averages; survey. **S:** "Don't have them all? Most people don't. We'll help you track them down." Link → seller guide.
4. **What we'll tell you honestly** — three short cards: what your home is likely to sell for and why; what's worth fixing and what isn't; what buyers will ask about flood and insurance.
5. **Client words** (sell-tagged testimonials, when published).
6. **FAQ** (page key `sell`): "What is my home worth?", "What do I have to disclose?", "Should I get a new roof before listing?", "How long will it take?" (answer: it depends, here is what drives it; no number).
7. **Closing band** repeating the valuation CTA.

### 4.4 Home valuation request `/sell/home-value`

Not an automated estimate. A person prepares it. The page says so.

- **H:** "What's your home worth? Ask someone who knows the street."
- **S:** "No algorithm. Tell us about your home and Karly will prepare a real comparison of recent nearby sales and talk you through it. No cost, no obligation."
- **Two-step form** on one page (step 2 revealed by a plain fieldset, no script required; with JS it becomes a two-panel flow with a progress label "Step 1 of 2"):
  - Step 1, the home: property address (street, city, ZIP; `autocomplete` street-address tokens), property type (select), approximate year built (optional), "Anything we should know?" (optional: updates, roof age, elevation, flood history).
  - Step 2, you: name, email, phone (email or phone required), preferred contact (call / text / email), timeframe (select: just curious, within 3 months, 3–6 months, 6–12 months), consent line.
- **CTA:** "Request my home value".
- Side panel (below on mobile): "What you'll get" (three bullets: comparable recent sales, a suggested price range with reasoning, what would move the number) and "What happens next" (a response-time sentence from a content block; blank hides it) and Karly's portrait and name.
- No testimonial carousel, no countdown, no gated "enter email to see your number" trick.
- Thanks page `/thanks/valuation`: "Got it. Karly will be in touch about {street address}." plus "While you wait: the bayou-ready folder" link.

### 4.5 Relocating to Houma `/relocation`

A real, ungated guide. The page ranks for "moving to Houma" searches and earns the lead by being useful; the packet is a personal follow-up, not a paywall.

1. **Hero.** **H:** "Moving to Houma? Welcome. Here's how it works down here." **S:** "A straight-talking guide to living in Terrebonne and Lafourche, from the people who'll help you find a house."  **CTA:** "Request my relocation packet" → `#packet`. On-page table of contents (anchor links).
2. **Getting your bearings.** Houma is the seat of Terrebonne Parish; Thibodaux is the seat of Lafourche Parish, up Bayou Lafourche; the bayous run north to south and so do the roads; "up the bayou" and "down the bayou" are directions. Simple illustrated map (inline SVG, not an embed) of the two parishes with the communities marked. **[CONFIRM]** all geography copy.
3. **Where people live.** Cards to each community and parish page.
4. **Work and the commute.** Oil and gas, marine and shipbuilding, the Port of Terrebonne, Port Fourchon down LA 1, healthcare, Nicholls State University and Fletcher Technical Community College. A table of approximate drive times from Houma (to Thibodaux, Port Fourchon, Morgan City, New Orleans, Louis Armstrong airport) **rendered only from admin-entered rows; none seeded** **[CONFIRM]**. Sub-section **"Working a hitch"**: buying around a 7/7, 14/14 or 28/28 rotation; video tours; signing documents remotely; what to arrange if closing day lands offshore (ask us and the title company early).
5. **Water, weather and insurance — the honest part** (Haint Blue). Three short paragraphs with links to the guides: flood zones and elevation; flood and homeowners insurance (get quotes before you commit); hurricane season and what "prepared" looks like in a house. **S:** "None of this should scare you off. It should just be part of your math."
6. **Schools.** Neutral and factual: public schools are run by each parish's school district; there are parochial and private schools; attendance zones depend on the address, so verify with the district. Link out to the Terrebonne Parish School District, Lafourche Parish School District and the state's Louisiana School Finder. **No rankings, grades or adjectives about any school** (fair housing).
7. **Daily life.** Food (boiled seafood, plate lunches, king cake season), fishing and the camp culture, Mardi Gras parades in Houma and Thibodaux, Rougarou Fest in the fall, the Thibodaux Firemen's Fair, festivals most weekends in season. **[CONFIRM]** every named event and keep the list to ones Karly actually recommends.
8. **Cost of living and taxes, briefly.** What to ask about: homestead exemption, property tax by parish and ward, insurance as part of the monthly payment. Links to the parish assessors. No figures seeded.
9. **Newcomer checklist.** Utilities, driver's licence and vehicle registration, voter registration, parish emergency alerts sign-up, hurricane plan. Link-outs only.
10. **Relocation packet** `#packet`. **H:** "Tell us about your move. We'll build your packet." **S:** "A short list of neighbourhoods that fit your commute and budget, current homes to consider, and answers to whatever you're wondering about. Sent by a real person." Form: name, email, phone (optional), moving from (city/state), timeframe (select), where you'll be working (optional text; drives the commute advice), budget range (optional select), household needs (optional text), consent. **CTA:** "Request my relocation packet".
11. **FAQ** (page key `relocation`). **Closing band.**

### 4.6 Vacation and short-term rentals `/vacation-rentals`

Scope question Q5 (guest stays, owner management, or both) is still open, so the page is two clearly separate doors, each of which can be unpublished independently (`ServicePage` gains `ShowStaySection`, `ShowOwnSection`).

1. **Hero.** **H:** "A beautiful day is even better from a camp." **S:** "Short stays in bayou country, and help for owners who rent theirs."
2. **Two doors** (large cards): **"I want to stay"** and **"I own a property"**; each scrolls to its section.
3. **Stay.** **H:** "Come fish, eat and slow down." Copy about what a stay here is: fishing, festivals, family visits, work stays. If Karly supplies rental properties, a simple card list (photo, name, sleeps, one line, "Ask about dates") from `ContentBlock`/media rows; no calendar, no booking, no prices unless supplied. Inquiry form: name, email or phone, dates or month, party size, what you're coming for. **CTA:** "Ask about a stay".
4. **Own.** **H:** "Own a camp or a rental? Let's make it easier." What the firm can do (wording pending Q5) and a short "before you rent it out" list: check parish and municipal rules and licences for your address, taxes on short stays, insurance for rental use, flood and storm plan for guests. Links to parish offices; no legal conclusions stated. Form: name, email or phone, property address or area, currently renting? (yes/no), message. **CTA:** "Talk about my property".
5. **Buying a camp.** One paragraph and a shortcut chip row: "Camps for sale", "On the water" → search.
6. **Closing band.**

### 4.7 Communities index `/areas`

- **H:** "Find your side of the bayou." **S:** "Every community down here has its own pace. Start with the one that sounds like you."
- Illustrated two-parish map (same SVG as relocation) with labelled, linked markers; below it the same destinations as an ordinary card grid (the list is the accessible equivalent of the map).
- Group 1 "Communities": Houma, Bayou Cane, West End, Thibodaux. Group 2 "Parishes": Terrebonne, Lafourche.
- **CTA:** "Search all homes" (when configured).
- Karly may add more areas in admin (for example Gray, Schriever, Bourg, Chauvin, Raceland); the layout handles any count.

### 4.8 Community page `/areas/{slug}` (template)

Every section is a field on `Area`; a blank field hides its section. Order:

1. **Hero:** arch photo, eyebrow "{Parish} Parish", **H:** area name, **S:** one-sentence character line. **CTA:** "Search homes in {area}" (link-out) and "Ask about {area}".
2. **At a glance:** a small definition list: parish, nearby communities, main roads, nearest hospital, school district (linked). Only filled rows render.
3. **Living here** (`LivingBody`): what the place is like, described through places and things, not people.
4. **Homes and streets** (`HomesBody`): the kinds of houses and lots you find; typical ages and styles.
5. **Water and elevation** (`FloodBody`, Haint Blue): how water behaves here in general terms, the reminder that flood zone is address-specific, and three link-outs: FEMA Flood Map Service Center, the LSU AgCenter flood map portal, the parish floodplain office. Never a statement that an area "doesn't flood".
6. **Getting around** (`CommuteBody`): roads, bridges, typical destinations.
7. **Schools** (`SchoolsBody`): district link and "verify the attendance zone for the exact address". No ratings.
8. **Eat, play, gather** (`LocalBody`): a short list of local institutions Karly personally recommends.
9. **Search shortcuts:** chips scoped to the area: "All homes in {area}", price bands, "On the water" where relevant.
10. **Featured listings in this area** (when a `FeaturedListing` is tagged to the area).
11. **Nearby communities** cards. **Closing band** with the area preselected in the form's hidden context.

Seed copy for each area (all **[CONFIRM]**; published only after Karly edits):

| Area | Hero line (seed) | Notes for the body |
| --- | --- | --- |
| Houma | "The heart of Terrebonne: bayous, bridges and a downtown worth walking." | Parish seat; Bayou Terrebonne and the Intracoastal through town; historic downtown and courthouse square; established neighbourhoods and newer subdivisions; hospitals; Mardi Gras parades; Rougarou Fest |
| Bayou Cane | "Close to everything on the north side of Houma." | Unincorporated community adjoining Houma; subdivisions, shopping and services along the main corridors; easy reach of US 90 |
| West End | "Quiet streets on Houma's west side." | **Karly to define the boundaries and character of "West End" as she uses the term**; seed body is two neutral sentences only |
| Thibodaux | "A college town on Bayou Lafourche." | Lafourche Parish seat; Nicholls State University; historic downtown; Thibodaux Regional; Firemen's Fair |
| Terrebonne Parish | "From Houma to the Gulf." | Parish overview; the bayou communities south of Houma (for example Chauvin, Dulac, Montegut, Bourg); camps and fishing; the levee system; links to parish government, floodplain office, school district, emergency preparedness |
| Lafourche Parish | "One long bayou, top to bottom." | Thibodaux and Raceland down to Galliano, Golden Meadow and Port Fourchon on LA 1; shipbuilding and port work; links to parish government, school district, emergency preparedness |

### 4.9 Guides index `/resources`

- Haint Blue hero. Eyebrow "Guides". **H:** "Clear skies. Straight answers." **S:** "Plain-English guides to buying, selling and living in South Louisiana, written here, with links to the official sources."
- Grouped cards: **Water and weather** (flood zones and elevation certificates; flood insurance; homeowners and wind insurance; hurricane readiness), **Buying** (buyer guide; closing in Louisiana), **Selling** (seller guide and the bayou-ready folder), **Moving here** (links to `/relocation`), **Market notes** (when any exist).
- A "Look it up yourself" strip of official link-outs (FEMA Flood Map Service Center, LSU AgCenter flood maps, FloodSmart, Louisiana Department of Insurance, parish floodplain and emergency-preparedness offices, state "Get a Game Plan"). External links are marked with an icon and "opens the {site name} website".
- **CTA:** "Have a question we didn't answer? Ask us." → `/contact`.

### 4.10 Guide page `/resources/{slug}` (template)

- Breadcrumb; eyebrow category; **H1** title; summary (lead paragraph); "Reviewed {month year} by {name}" line (from `ReviewedOn`, `ReviewedBy`; hidden when blank); estimated reading time.
- Body in the 720 px column, rendered by the safe formatter (headings, paragraphs, lists, links, bold). Key-point callouts on Haint Blue. A "Questions to ask" checklist box. Print stylesheet so a guide prints as a clean handout with the firm's NAP at the foot.
- **Sources** list (from `GuideSource` rows): official links only.
- Standard note at the foot of every guide (content block): "This guide is general information, not insurance, legal, tax or engineering advice. Flood zones, premiums and rules change and depend on the exact address. Talk to a licensed insurance agent, your lender and the parish floodplain office about your situation."
- **Inline CTA** matched to the guide's category (buying guides → "Request a showing" / "Talk with an agent"; selling → "Get my home's value"; water and weather → "Ask us about a specific address").
- "Keep reading" three related guides. **Closing band.**

**Seeded guides** (all seeded **unpublished**; each is published only after Karly reviews it, and the insurance ones ideally after a local insurance agent reads them):

| Slug | Title | What it must cover |
| --- | --- | --- |
| `flood-zones-and-elevation-certificates` | "Flood zones and elevation certificates, in plain English" | What the letters on a flood map mean in general (high-risk zones beginning with A or V; moderate/low-risk X); base flood elevation; why zone is per address; that Terrebonne's current FEMA maps took effect in September 2023 **[CONFIRM]** and maps do change; what an elevation certificate is, who prepares it (a licensed surveyor or engineer), how to ask the seller or the parish floodplain office for an existing one; how levees and pump systems figure in without promising protection; how to look up an address |
| `flood-insurance-in-south-louisiana` | "Flood insurance: what to ask before you make an offer" | Homeowners policies don't cover flood; lenders require flood insurance for federally backed loans in high-risk zones; NFIP versus private flood; that NFIP pricing (Risk Rating 2.0) now weighs more than the zone and elevation, so the only real number is a quote for that address; ask whether the seller's NFIP policy can be assigned to the buyer; waiting periods; get the quote during the inspection window; preferred-risk is not "no risk" |
| `homeowners-and-wind-insurance` | "Homeowners, wind and hail: the other insurance conversation" | Named-storm and hurricane deductibles are usually a percentage of the dwelling coverage; roof age and type drive insurability; wind-mitigation features; the FORTIFIED roof standard and that Louisiana requires insurers to offer discounts for it (link to the Department of Insurance; no percentages quoted); Louisiana Citizens as the insurer of last resort; shop early; ask the seller for their declarations page |
| `hurricane-ready-homes` | "Hurricane-ready: what to look for in a house, and what to do each June" | For buyers: roof, openings and shutters, elevation, drainage, generator and transfer switch, trees, where the water goes. For owners: a June checklist, documents and photos for claims, evacuation routes and parish alert sign-ups, what to do with a listed home when a storm is forecast. Links to parish emergency preparedness and the state plan |
| `buying-a-home-in-south-louisiana` | "The buyer's guide" | Steps from first talk to keys; pre-approval; the inspection/due-diligence period; termite (wood-destroying insect) reports; flood and wind checks; appraisal; closing |
| `selling-a-home-in-south-louisiana` | "The seller's guide and the bayou-ready folder" | Pricing; preparation; disclosure in general terms (the state property disclosure document); the folder; showings; offers; closing |
| `closing-in-louisiana` | "Closing day in Louisiana" | Louisiana's civil-law vocabulary (act of sale, notary, title company), what happens at the table, what to bring, remote and power-of-attorney options to ask the title company about, homestead exemption as something to file for after closing (link to the parish assessor; no figures) |

### 4.11 About `/about`

1. **Hero.** Eyebrow "About". **H:** "A small brokerage with a sunny name and a straight way of doing things."
2. **Our story** (`about.body`; Karly's words). Seed: three neutral sentences, no dates, no numbers.
3. **Karly Rodrigue, broker.** Large arch portrait; her bio; license line; phone and email (when filled); **CTA** "Contact Karly" → `/agents/karly-rodrigue#contact`.
4. **How we work** — four commitments, each one sentence: We answer. We tell you the flood zone first. We'd rather lose a sale than sell you the wrong house. We know who to call. **[CONFIRM]** Karly is comfortable standing behind each.
5. **The team** strip → `/agents`.
6. **The office.** Address, hours, map link (a link to the map URL in settings, not an embedded map), a photo of the office front if it is a public office (section 11).
7. **In the community** (optional content block: memberships, sponsorships, causes; hidden when blank).
8. **Closing band.**

### 4.12 Agents `/agents` and `/agents/{slug}`

- **Index. H:** "The people who'll pick up the phone." Arch-portrait cards: name, title, license line, phone, "View profile". Seeded and published: **Karly Rodrigue** (broker) and **Angela Fanguy** (agent; confirmed by current listing flyers).
- **Profile.** Portrait; name (H1); title; license line; phone (tap to call), text and email buttons when filled; bio; "Communities I know best" (links to areas; optional); that agent's testimonials (when published); **contact form** routed to the agent (`Kind = Agent`), heading "Send {first name} a note". `Person` JSON-LD with `worksFor`.
- The primary nav always says **About** (→ `/about`); `/agents` is reached from About, the home page, and the footer. The earlier one-agent/many-agents nav switch is removed.

### 4.13 Reviews `/reviews`

Only real words supplied or approved by Karly, or links out to the platforms where reviews live. Nothing is written by us, paraphrased, or scraped.

- **H:** "In their words."
- When review-profile URLs are set: a row of buttons "Read our reviews on Google", "…on Zillow", "…on Facebook" (each rendered only if its URL is filled). No star ratings or counts are displayed or marked up unless they are admin-entered `Stat` rows Karly vouches for, and never in JSON-LD.
- Published `Testimonial` rows as quote cards: quote, attribution exactly as approved (for example first name and last initial, community), service tag (bought / sold / relocated / stayed), optional date, optional "Originally posted on {source}" link.
- **CTA:** "Worked with us? Leave a review" → Google review link (when set).
- The page, its nav/footer links and the home section exist only when at least one testimonial is published or one review URL is set. Otherwise `/reviews` is 404 and absent from the sitemap.

### 4.14 Contact `/contact`

- **H:** "Let's talk." **S:** "Call, text or send a note. A real person answers."
- Two columns. Left: the form (name; email; phone; "What can we help with?" select: buying, selling, relocating, a rental, something else; message; preferred contact; consent). **CTA:** "Send my message". Right: NAP block, hours, tap-to-call and tap-to-text buttons, email, "Get directions" link, the agents' faces with direct numbers, social links.
- Below: three shortcut cards to the specialised forms: "Get my home's value", "Request a showing", "Request a relocation packet".
- No embedded third-party map (privacy, performance, CSP). A static illustrated locator or nothing.

### 4.15 Shared closing band (every page)

Linen band with the key rule above it. The key mark with the sign-off "The key to your beautiful day." in Cormorant italic, then **H:** "It's a beautiful day to get started." **S:** context-specific one-liner. **CTA primary** is the page's main conversion; **secondary** is always "Call {phone}" when a phone is filled, else "Contact us". A small portrait of Karly with "You'll hear from Karly or one of our agents."

### 4.16 Market notes `/resources/market-notes` (optional)

Recommendation: **do not launch with a blog.** An empty or stale blog damages a boutique brand more than no blog. Instead, market notes are simply `Guide` rows in the category `MarketNotes` with a publication date: short, dated observations Karly writes when she has something to say. The list page and its links appear only when at least one is published. There is no blog engine, tags, comments, or RSS in v1. Any statistic in a market note must name its source and date; MLS-derived figures need the MLS's permission and attribution wording (section 11).

### 4.17 Thanks pages `/thanks/{kind}`

One template, per-kind content blocks: a confirmation line naming what was received, "What happens next" (content block; blank hides), who will reply (portrait and name), and one next-best action (valuation → seller guide; showing → buyer checklist; relocation → communities; contact → guides; newsletter → latest guide). `noindex`.

### 4.18 Accessibility statement `/accessibility`

Short page: our target (WCAG 2.2 AA), how to report a problem (phone and email from settings), and that we will help by phone with anything the site makes difficult.

---

## 5. Listing search integration

The brokerage site stays a pure link-out client of the search service; the search service lives in a separate repository and is reached only through its public link contract (`docs/contracts/SEARCH_URL_CONTRACT.md`). All URLs come from this site's own `SearchLinkBuilder`.

| Touchpoint | Mechanism |
| --- | --- |
| Header **Search homes**, mobile action bar | Anchor to `{SearchBaseUrl}/` |
| Quick search (home hero, `/buy`) | `<form method="get" action="/go/search">` with `q`, `minPrice`, `maxPrice`, `beds`; 302 to the search service |
| **Shortcut chips** (home, `/buy`, area pages, vacation rentals) | `SearchShortcut` rows (label, group, canonical query string, optional area, sort order, published). Rendered as anchors built by `SearchLinkBuilder`. Admin can paste a URL from the search site and the canonical query is extracted |
| Area "Search homes in {area}" | `Area.SearchQueryString` |
| "See all our listings" | Query `ours=1` |
| **Featured listings** | `FeaturedListing` rows: the firm's **own** listings only, hand-entered (photo, headline, city, price text, status text, link target, optional area, **required expiry date**, default 30 days). The card links out to the listing's page on the search service (or any URL Karly gives while search is not live). Expired rows vanish; the admin dashboard warns three days before. No MLS data is copied automatically, and other brokers' listings are never featured, which keeps the site outside IDX display rules |
| Return path | Every link carries `returnUrl` (when enabled) so the search site shows "Back to Beautiful Day Realty" |

Seeded shortcuts (unpublished until search is connected): the four communities; Under $200k; $200k–$350k; $350k–$500k; $500k and up; On the water; Camps; New construction; Land and lots. Query strings use only parameters defined in the search contract (`city`, `minPrice`, `maxPrice`, `type`, `features`, `days`); a lifestyle shortcut whose filter the feed cannot support stays unpublished.

With `SearchBaseUrl` blank, no search CTA, chip, or "our listings" link exists anywhere; the home hero falls back to "Talk with Karly".

---

## 6. Lead capture and conversion

### 6.1 The four offers plus two

| Offer | Where | `Lead.Kind` | Fields beyond name and email-or-phone | Why someone says yes |
| --- | --- | --- | --- | --- |
| Home value | `/sell/home-value`; CTAs on home, sell, seller guide, footer | `Valuation` | Address, type, year, notes, timeframe, preferred contact | A real person's opinion of their own street |
| Relocation packet | `/relocation#packet`; home strip; area pages for out-of-area referrers | `RelocationPacket` | Moving from, timeframe, workplace, budget, needs | Personal shortlist tied to their commute |
| Showing request | `/buy#showing`; buyer guide | `Showing` | Address/MLS/link, preferred times | Concrete next step, rotation-friendly |
| Newsletter ("Beautiful Day notes") | Footer and guide pages, **only when `NewsletterEnabled`** | `Newsletter` | Email only | New guides and market notes, a few times a year |
| General and per-service inquiry | `/contact`, service pages | `Contact`, `Buy`, `Sell`, `Relocation`, `VacationRental` | Per BD | Low-friction question |
| Agent note | Agent profiles | `Agent` | Message | Talk to a specific person |

Newsletter recommendation: ship the capability **off**. Turn it on only when Karly commits to sending something at least quarterly; the site collects and exports addresses (CSV), and sending happens in whatever mail tool she chooses. Collecting emails for a newsletter that never arrives is a broken promise.

The relocation packet is deliberately **not** a gated PDF. The guide is free to read (it earns search traffic and trust); the packet is tailored follow-up from a person, which converts better for a boutique and needs no document infrastructure.

### 6.2 Form design rules

- One column; labels above fields; never placeholder-as-label; required fields marked with text "(required)", optional ones marked "(optional)".
- Minimum fields. Every form works with name plus one contact method. Nothing asks for information the firm will not use in the first reply.
- Correct `type`, `inputmode` and `autocomplete` on every field (`name`, `email`, `tel`, `street-address`, `postal-code`) so phones autofill (also satisfies WCAG 2.2 "Redundant entry").
- Preferred contact: call / text / email. **Consent line** under the button, stored verbatim with the lead: "By sending this, you agree that Beautiful Day Realty may contact you about your request by the method you chose. We don't sell your information. Privacy policy." Text messages are only sent to people who picked "text". No pre-ticked boxes.
- Server-side validation with an error summary at the top (focus moved to it, each error linked to its field) plus inline messages; entered values are always preserved.
- Spam protection stays invisible (honeypot, timing, rate limit). No CAPTCHA in v1.
- Buttons say what happens ("Request my home value"). On submit the button text does not need script to prevent double posts; Post/Redirect/Get does that.
- Each form names the human: "Goes to Karly Rodrigue, Broker" (from the roster), with a small portrait.
- A "what happens next" sentence sits beside every form, from a content block; Karly must confirm any response-time promise before it is published.
- Leads record `SourcePath`, the HTTP referrer host, and any `utm_*` parameters present on the landing URL (carried in hidden fields, no cookies) so Karly can see which postcard, sign or post worked.
- **Visitor acknowledgement email** (new; BD section 5): when the lead has an email and `SendAcknowledgements` is on, a short plain-text confirmation is queued ("We received your request… — Karly"). Subject and body are per-kind content blocks. It contains no marketing and nothing the visitor typed beyond their first name.

### 6.3 Conversion architecture

- **One primary action per page**, repeated at top, mid-page and in the closing band; secondary action is always a phone call.
- **Phone is a first-class conversion.** Header phone link, mobile action bar, closing band. Many local clients would rather call or text than fill a form; the design respects that.
- **No pop-ups, exit-intent modals, chat widgets, or forced registration.** They contradict the brand and hurt performance and accessibility.
- **Short print URLs** for yard signs and postcards: `/home-value` (301 → `/sell/home-value`). Add more aliases only when a campaign needs one.
- **Measurement without cookies:** the admin dashboard shows leads by kind, by month and by source path/UTM. Page analytics, if wanted, is Cloudflare Web Analytics (cookieless, no consent banner), enabled by the existing `AnalyticsSnippetEnabled` setting, with the CSP widened only when it is on.

### 6.4 Trust signals (only real ones)

In order of weight for this audience:

1. **Faces and names**: Karly and Angela, photographed locally, on the pages where forms live.
2. **A local street address and a local number** in the header/footer, identical everywhere (section 8.2).
3. **The guides themselves**, with review dates and official sources.
4. **Client words** with attribution and a link to the platform they came from.
5. **Licensing and compliance in plain sight**: brokerage name, "Licensed in Louisiana" line, license numbers, Equal Housing Opportunity mark, REALTOR(R) and MLS marks only if membership is confirmed.
6. **Statistics** only if Karly supplies and vouches for them, each with an "as of" date in its label.
7. **Community ties**: memberships, sponsorships, causes (About page), when supplied.

Never: invented or "representative" testimonials, stock-photo "clients", unverifiable badges, award logos without proof, countdown timers, "3 people are looking at this" patterns.

---

## 7. Content compliance guardrails

- **Louisiana advertising rules.** Our reading (to be confirmed by Karly against the Louisiana Real Estate Commission's advertising rules, LAC 46:LXVII Chapter 25, and R.S. 37:1455): every page must identify the brokerage by its licensed name, and internet advertising should disclose the brokerage name, the city and state of its office, and the jurisdiction(s) in which it is licensed; agent pages show the agent's name as licensed alongside the brokerage. The footer therefore always carries the legal name, office city/state, phone and the license line, and **the site does not launch with a blank phone or blank license line** (they are "required to launch" items in the admin setup checklist, section 9 of BD). Exact wording comes from Karly (section 11).
- **Fair housing.** Section 1.4 rule; Equal Housing Opportunity mark and a one-line statement in the footer; the admin editors for areas and guides show a short reminder ("Describe the place, not the people. No school ratings.").
- **Insurance, legal, tax, flood.** Guides give general information with sources and the standard note (4.10). No premiums, no percentages, no "this area doesn't flood", no advice to decline coverage.
- **Testimonials.** Only with the client's permission in a form Karly keeps; attribution as approved.
- **MLS data.** No listing data or MLS statistics on this site except the firm's own featured listings and sourced, permitted figures in market notes.
- **Photos.** Releases and permissions as in 2.5.

---

## 8. Local SEO, accessibility, performance

### 8.1 Structured data (JSON-LD, built only from filled fields)

| Page | Types |
| --- | --- |
| `/` | `RealEstateAgent` (the firm: `name`, `legalName`, `url`, `logo`, `image`, `telephone`, `email`, `address`, `geo`, `openingHoursSpecification`, `areaServed` from published areas, `sameAs` from social and Google Business Profile URLs, `founder`/`employee` references) and `WebSite` |
| `/contact`, `/about` | The same `RealEstateAgent` node (same `@id`) |
| `/agents/{slug}` | `Person` (`name`, `jobTitle`, `image`, `telephone`, `worksFor` → the firm `@id`) |
| `/areas/{slug}` | `WebPage` with `about` → `Place` (name, containing parish); `BreadcrumbList` |
| `/resources/{slug}` | `Article` (`headline`, `datePublished`, `dateModified` from `ReviewedOn`, `author`, `publisher`); `BreadcrumbList` |
| Service pages | `Service` with `provider` → the firm, `areaServed` |
| All inner pages | `BreadcrumbList` |

Not used: `AggregateRating`/`Review` markup for the firm's own reviews (self-serving review markup is against Google's guidelines); `FAQPage` markup (no longer shown for sites like this; the visible FAQ is what matters).

### 8.2 NAP consistency

- One canonical NAP, stored once in `SiteSettings` and rendered by one `NapBlock` component (footer, contact, about, print footer, JSON-LD). No other component prints the address or phone.
- Canonical form, to match the Google Business Profile character for character: **Beautiful Day Realty, LLC · 210 Edith St, Houma, LA 70360 · (985) 870-0790** **[CONFIRM the exact name, suite, and that this is the office line]**.
- Phone displays as `(985) 870-0790` and links as `tel:+19858700790`; JSON-LD uses `+1-985-870-0790`.
- The same NAP string should then be made identical on: Google Business Profile, Facebook, Instagram bio, Zillow/Realtor.com/Homes.com agent profiles, the local board/MLS roster, Bing Places and Apple Business Connect. This is a checklist item for Karly (section 11), not code.

### 8.3 Google Business Profile alignment

- GBP website link → the home page with `?utm_source=google&utm_medium=organic&utm_campaign=gbp`; the canonical tag strips it.
- GBP primary category "Real estate agency"; services listed there mirror the four service pages by name; hours identical to the site's; service areas mirror the published `Area` rows.
- `SiteSettings.GoogleBusinessProfileUrl` feeds `sameAs`; `GoogleReviewUrl` (the "write a review" short link) feeds the reviews page.
- If 210 Edith St is **not** a staffed public office, the GBP should be a service-area business with the address hidden, and the site should drop "Get directions" and the office photo while still showing the address text the license rules require. Karly decides (section 11).

### 8.4 On-page SEO

- Title pattern: `{Page} | Beautiful Day Realty, Houma, LA` (home: `Beautiful Day Realty | Houma and bayou-parish real estate`). Unique meta descriptions under 155 characters from content fields.
- One H1 per page; headings in order; descriptive link text (never "click here").
- Community and guide pages are the organic growth engine: each targets one place or one question ("homes in Bayou Cane", "do I need flood insurance in Houma") with original, specific copy. Thin or duplicate area pages stay unpublished.
- Internal linking: every guide links to at least one service page and two guides; every area links to its parish and neighbours; service pages link to the relevant guides.
- Canonical URLs, Open Graph and Twitter card tags with a 1200 x 630 image (the stacked logo centred on onyx by default; a page's hero derivative with an onyx logo strip where one exists).
- `sitemap.xml` includes published services, areas, guides, market notes, agents, reviews (when live); excludes thanks pages, `/go/*`, admin. `lastmod` from `UpdatedUtc`.
- Outbound search links are plain `<a>` links to the firm's own search subdomain; `/go/search` is `Disallow`ed in robots.txt.

### 8.5 Accessibility: WCAG 2.2 AA, verified

Target: conform to WCAG 2.2 level AA on every public page. Specific commitments:

- Colour contrast per section 2.2; no information by colour alone (external-link icon, required text, error icons plus text).
- Fully keyboard-operable: skip link first in the tab order; visible focus (2.7); logical order; the mobile menu and FAQs are native `<details>`; no keyboard traps.
- **2.2 additions:** focus never hidden under the sticky header or mobile bar (`scroll-padding`); targets at least 44 px (minimum 24); no dragging interactions; consistent placement of help (phone/contact in the same place on every page); no redundant entry in the two-step valuation form; no cognitive tests (no CAPTCHA); honeypot hidden from assistive technology with `aria-hidden` and `tabindex="-1"`.
- Landmarks (`header`, `nav`, `main`, `footer`), one H1, labelled regions, `lang="en"`.
- Forms: programmatic labels, `aria-describedby` for hints and errors, error summary with focus management, `autocomplete` tokens.
- Images: alt text required in admin for every content image (the upload dialog will not save without either alt text or "decorative" ticked).
- Text resizes to 200% and reflows at 320 px width without horizontal scrolling; line height and spacing overrides do not break layout.
- Motion per 2.8; nothing flashes.
- The day line and storm notice are ordinary text in the page (not `role="alert"`), placed before the header nav.
- Verification each slice: automated axe checks in the integration tests for every public route (zero violations), plus a manual pass per release: keyboard only, 200% zoom, a screen reader (NVDA with Firefox or Chrome), Windows High Contrast, and reduced motion.

### 8.6 Performance budget

Measured on a mid-range phone profile over throttled 4G (Lighthouse mobile), per page:

| Metric | Budget |
| --- | --- |
| Largest Contentful Paint | ≤ 2.0 s |
| Cumulative Layout Shift | ≤ 0.05 |
| Interaction to Next Paint | ≤ 150 ms |
| Total Blocking Time | ≤ 100 ms |
| Lighthouse scores | Performance ≥ 95, Accessibility 100, Best Practices 100, SEO 100 |
| HTML (compressed) | ≤ 30 KB |
| CSS (compressed, one file) | ≤ 35 KB |
| JavaScript (compressed, total) | ≤ 20 KB, none render-blocking, none required for content or forms |
| Fonts | ≤ 120 KB, 4 files, 2 preloaded |
| Hero image | ≤ 140 KB at mobile width, ≤ 280 KB at desktop |
| Total transfer, home, mobile | ≤ 700 KB |
| Third-party requests | 0 (1 if Cloudflare Web Analytics is enabled) |

How: static SSR; one hand-written stylesheet built on the tokens (no CSS framework); inline SVG icons; responsive `<picture>` with WebP derivatives and explicit dimensions; `fetchpriority="high"` on the hero only; lazy loading below the fold; long-lived immutable caching on fingerprinted static assets and `/media`; Brotli at Cloudflare; no web-font CDN, no map embed, no chat, no tag manager.

---

## 9. Component inventory (for the implementer)

Razor components, all static SSR: `SiteHeader`, `DayLine`, `NoticeBar`, `MobileActionBar`, `SiteFooter`, `NapBlock`, `LogoSlot`, `Hero`, `QuickSearch`, `ShortcutChips`, `ServiceDoorCard`, `AreaCard`, `GuideCard`, `FeaturedListingCard`, `AgentCard`, `TestimonialQuote`, `StatsBand`, `KeyRule`, `KeySignOff`, `ArchImage` (wraps `<picture>`), `Callout` (haint band), `Checklist`, `FaqList`, `Breadcrumbs`, `ClosingBand`, `LeadForm` (configured per kind), `ErrorSummary`, `Icon`, `ExternalLink`, `JsonLd`. Styles: `tokens.css` (section 2 values as custom properties) concatenated into one `site.css`.

---

## 10. Changes made to the other design documents

Applied directly; summarised here so the implementer can see the delta. File names are as staged in the working folder; the brokerage files move to the `BeautifulDayRealty` repository (list in `BROKERAGE_ARCHITECTURE.md` section 8), where `BROKERAGE_ARCHITECTURE.md` becomes `ARCHITECTURE.md` and `BROKERAGE_BUILD_SLICES.md` becomes `BUILD_SLICES.md`.

**`BROKERAGE_SITE_DESIGN.md`**

1. Header: this file (BX) is the brand/UX authority; BD defers to it for layout and copy.
2. Section 2 (known vs unconfirmed): logo is client-supplied (`assets/brand/bdr-logo-original.jpg`; no logo design; interim transparent PNGs, then a vector recreation); palette and type are derived from the logo; Angela Fanguy is confirmed and seeded published; Karly's and Angela's phone numbers are known and seeded (still data, still editable); guides, FAQs and community copy are seeded unpublished.
3. Section 3 (pages): added `/sell/home-value` (+ `/home-value` alias), `/resources`, `/resources/{slug}`, `/resources/market-notes`, `/reviews`, `/accessibility`, `/thanks/{kind}`; expanded home, service, area and agent page content; nav is fixed (**Buy, Sell, Relocate, Rentals, Communities, Guides, About**) and the one-agent nav switch is removed; added the day line, notice bar and mobile action bar.
4. Section 4 (data model): `SiteSettings` gains three logo slots, text number, map URL, geo, public-office flag, structured hours, Google Business Profile and review URLs, newsletter, acknowledgement and day-line toggles; new entities `SiteNotice`, `Guide`, `GuideSource`, `Faq`, `SearchShortcut`, `FeaturedListing`, `DriveTime`; `Area` gains `Kind`, hero line and sectioned bodies; `Testimonial` gains source, service tag and agent; `ServicePage` gains stay/own toggles; `Lead.Kind` gains `Valuation`, `RelocationPacket`, `Showing`, `Newsletter` and leads capture referrer/UTM; `Media` gains derivatives, alt/decorative, and sanitised SVG for logo slots.
5. Section 5 (lead capture): the named offers, the visitor acknowledgement email (replacing "no auto-reply"), per-kind thanks pages, error handling.
6. Section 6 (search links): now states the two-repository boundary and the contract document; adds shortcut chips, "our listings", featured own listings.
7. Section 7 (admin): editors for the new entities, required-to-launch checklist, alt-text enforcement, fair-housing reminder.
8. Section 8 (SEO): expanded structured data, NAP single-source rule. New section 9: accessibility and performance by reference to BX.
9. Open questions updated (Q1, Q2, Q4 partly resolved; new Q7 to Q10).

**Build slices (split in two)**

- `BROKERAGE_BUILD_SLICES.md` (new; brokerage repo): its own `S0`; new `A1` brand assets; `B1` rebuilt around the design system; `B2` adds settings, logo slots, SVG sanitising and image derivatives; `B3` adds FAQs, reviews and the full home composition; `B4` seeds Angela published and drops the nav switch; `B5` builds sectioned community and parish pages; `B6` adds valuation, showing, relocation-packet and newsletter forms, acknowledgements and UTM capture; new `B9` guides, `B10` storm mode and market notes, `B11` featured own listings, `B12` newsletter go-live (optional); `B7` gains structured data, accessibility and performance acceptance; `B8` builds links to the contract document with its vectors as tests. Order: `S0 → A1 → B1–B6 → B9 → B10 → B7 → B8 → B11`.
- `BUILD_SLICES.md` (listing search repo): brokerage slices removed; its own `S0`; `SearchQuery`, `SearchLinks` and `ReturnLink` go into `ListingSearch.Contract`; `L3` freezes contract version 1; helpers previously in the shared library are created in the slices that first need them (`L6` palette, `L8` lead guard and email).

**Architecture (split in two)**

- `ARCHITECTURE.md` is now the listing search repository's architecture only: two repositories, two solutions, **no shared library**; `ListingSearch.Contract` as the executable form of the URL contract; the owned-copies policy.
- `BROKERAGE_ARCHITECTURE.md` (new): the brokerage repository's architecture: one web project with `Common/` and `SearchContract/` folders, SkiaSharp image derivatives and sanitised logo SVG, self-hosted fonts and self-only CSP, WCAG 2.2 AA, clarified non-goals (a person-answered valuation request and admin-edited guides are in scope; AVM, a blog engine and a newsletter sender are not), and the file moves.
- `SEARCH_URL_CONTRACT.md` (new; canonical in the listing search repo, copied into the brokerage repo): the versioned public link contract with canonical-form rules and 17 test vectors.
- `LISTING_SEARCH_DESIGN.md`: references to the shared library replaced; section 4 now points to the contract document as normative.

---
## 11. What Karly must supply or confirm

Grouped by urgency. Items in **bold** block launch.

**Identity and compliance**

- **Logo originals**: the vector file (AI, EPS, SVG or PDF) if one exists, the designer's name, and the names of the script and caps fonts. We only have a JPG on a black background, which cannot be used on light sections as it is; we are deriving transparent versions and recreating the key as SVG in the meantime (section 2.1).
- **Logo approvals**: (a) the single-tone dark version for light backgrounds, print and email; (b) the key used alone as a small mark and favicon; (c) the traced vector, side by side with her original; (d) confirmation that she owns the rights to the artwork.
- Sign-off on the palette and the Daybreak Gold accent (or the no-gold fallback) from one home-page screenshot.
- **Exact brokerage name as licensed**, and the **exact license/advertising line(s)** she wants in the footer and on agent pages (brokerage license number, her broker license number, "Licensed in Louisiana" wording), checked against LREC advertising rules.
- **Office phone**: confirm (985) 870-0790 is the number to publish as the brokerage line, and whether it accepts texts. Confirm Angela Fanguy's (985) 228-8471 for her profile.
- **Public email address** and the address(es) that should receive lead notifications.
- **Office hours**, or "by appointment".
- Is **210 Edith St a public, staffed office**? (Decides the map link, office photo and Google Business Profile type.)
- REALTOR(R) membership and local board/MLS name, if she wants those marks shown; the MLS's rules for quoting statistics.
- Domain name.

**People**

- **Karly's bio** in her own words (150–300 words), title as she wants it shown, and a portrait session (see shot list).
- Angela Fanguy: title, license line, short bio, portrait. Any other agents.
- Sign-off on the four "How we work" commitments (4.11).

**Proof**

- Testimonials she has permission to publish (quote, how to attribute, which service, date) and/or the URLs of her Google, Zillow, Facebook review profiles; the Google "write a review" link.
- Any statistics she will stand behind, each with an as-of date. None is fine.
- Community memberships and sponsorships, if any.

**Service definitions**

- Vacation / short-term rentals: guest stays, owner management, or both? Any specific properties to show (photos, name, sleeps, how to inquire)?
- Which parish is the third in "tri-parish" as she uses it, and should it have a page?
- What she means by "West End", and any other communities to add.
- Price bands and lifestyle shortcuts that match the local market.
- Whether she wants the newsletter, and how often she will really send it.
- The response-time promise she is willing to print ("We reply within…"), or none.
- Current own listings to feature (photo, headline, price, link) and who keeps them current.

**Content review**

- Read and edit every seeded guide before publication; ideally have a local insurance agent read the two insurance guides and a title company read the closing guide.
- Read and edit each community page; add her own recommended places to eat and things to do.
- Drive times she is comfortable publishing (relocation page).
- Privacy policy and terms text (seed text is a starting draft, not legal advice).

**Photography shot list** (one or two golden-hour sessions with a local photographer)

1. Hero: a Houma or bayou scene at sunrise, low horizon, calm space on the left (landscape and a portrait crop).
2. Karly: environmental portraits on a porch, by the bayou, downtown; one at the office door. Vertical, shot for an arch crop (headroom).
3. Each agent: matching environmental portrait.
4. One establishing image per community (Houma, Bayou Cane, West End, Thibodaux) and per parish.
5. Six to ten detail and lifestyle frames: porch swing, live oak, raised cottage, boat at a dock, downtown storefronts, a camp on the water, a seafood table.
6. The office exterior, if public.
7. Releases for every recognisable person and permission for every private home.

---

## 12. Research notes behind these decisions

- Boutique brokerage sites that convert lead with people and place rather than a listing wall, keep forms short, and treat neighbourhood guides as their main organic-search asset; the commonly recommended minimum set of forms is valuation, general contact and property inquiry. (Vendor sources; treated as directional, not as measured benchmarks.)
- Terrebonne Parish's current FEMA flood maps took effect on 7 September 2023, and under NFIP's Risk Rating 2.0 pricing depends on more than zone and elevation, which is why the guides push "get a quote for the address" over rules of thumb. The parish floodplain office provides elevation certificates on request where it holds them.
- Louisiana's Department of Insurance now requires insurers to discount premiums for FORTIFIED-designated homes; because amounts and effective dates differ by source and carrier, the guides link to the Department rather than quote figures.
- Public listing flyers confirm both agents and their phone numbers.
- Short-term-rental rules for Terrebonne and Lafourche could not be confirmed from primary sources, so the owner section tells people to check with the parish and states no rule.
- LREC advertising rule text could not be retrieved directly; section 7 states our reading and makes Karly's confirmation a launch item.

Sources: [Luxury Presence, real estate website design guide](https://www.luxurypresence.com/blogs/perfect-real-estate-agent-website/) · [Luxury Presence, neighborhood guides](https://www.luxurypresence.com/blogs/create-neighborhood-guide-real-estate/) · [Terrebonne Parish, Flooding in Terrebonne Parish](https://tpcg.org/floodplain) · [Terrebonne Parish, Flood Maps](https://tpcg.org/Floodplain/FloodMaps) · [Terrebonne Parish, Flood Maps and Risk Rating presentation](https://www.tpcg.org/files/Planning/floodplain/Flood-Maps-and-RR-Presentation.pdf) · [Louisiana Department of Insurance, wind mitigation](https://ldi.la.gov/windmitigation) · [Insurance Journal, Louisiana regulation sets mandatory discounts for fortified homes](https://www.insurancejournal.com/news/southcentral/2026/03/10/861210.htm) · [LREC advertising guidelines](https://lrec.gov/?p=144) · [Louisiana Administrative Code Title 46, Part LXVII](https://www.doa.la.gov/media/ybmbcplf/46v67.pdf) · [Terrebonne Parish license and permit requirements](https://tpcg.org/LicensePermit)
