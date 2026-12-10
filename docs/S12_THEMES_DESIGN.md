# S12. Themes: design (Classic preserved, Signature added)

Date: 2026-12-09. Architect document for the implementer. Build from this; where it and `BUILD_SLICES.md` disagree, this wins.

Inputs: the owner's request, and the owner's Signature package at `C:\Users\rdouglas\source\repos\RealEstateMLS\docs\BDR-Signature` (`CLAUDE.md` = implementation contract, `README.txt`, `index.html` + `signature.css` = visual reference, `assets/logo-light.png`, `logo-dark.png`, `logo-original.webp`). **Step 0 of the build copies that folder, unchanged, to `docs/BDR-Signature/` in this repository; it is read-only from then on** (like `docs/BDR-v3`). The reference is a static mock, not production code: its structure and values are matched, its placeholder data (phone number, address, agents, search form, "live listings" text) is **not** copied; every fact comes from the existing data.

What this slice delivers: a theme registry with two themes, `classic` (default, frozen) and `signature` ("Signature — Evergreen & Gold"); an admin **Appearance** page with preview, an explicit publish step and one-click return to Classic. **Signature is never activated by a deploy.**

## 1. Findings in the current code (checked 2026-12-09)

- **One stylesheet, linked in `App.razor`**: `@Assets["css/site.css"]`, plus three font preloads (the italic only on `/`). Admin pages load `admin.css` **on top of** `site.css` and use its tokens, so admin must always receive `site.css`.
- **Fonts**: Cormorant Garamond (upright + italic) and DM Sans, self-hosted WOFF2 in `wwwroot/fonts`. CSP: `font-src 'self'`, `style-src 'self'`, `script-src 'none'`. Guard tests forbid inline `style` attributes in Razor files and color literals outside the token block. The reference's Google Fonts `@import`, its `style="background-image…"` attributes and its `onsubmit` script therefore cannot be used.
- **HTML is not cached at the edge.** Every HTML response carries `Cache-Control: no-cache, no-transform`; Cloudflare is on its default (no "Cache Everything"). Admin and account responses are `no-store`.
- **The admin host serves no public page.** `UseAdminOnlyHostGate` answers a plain 404 on `admin.beautifuldayrealty.com` for anything except `/admin`, `/account`, `/css/`, `/fonts/`, `/images/`, `/media/`, health, robots and the two icons. The admin sign-in cookie is host-only, so it never reaches `www`.
- **Settings without a migration already exist**: the site notice (S9) lives in `ContentBlock` rows that only its own admin screen edits. `SiteContent` caches a snapshot for 60 seconds; `Invalidate()` clears it on save.
- **Single tenant.** One site, one database, one settings set. "Per brokerage / tenant-scoped" in the contract is satisfied by storing the choice in this site's own database; there is no tenant key to add.
- **No concurrency or audit mechanism exists** beyond `Entity.UpdatedUtc` and application logs. The theme change uses those (section 9.2).
- **There is no listing search, listing card or property page in this application** (ARCHITECTURE: non-goals). The search is a separate service linked through `SearchLink`; its address is blank in production today. The contract's "filters, listing cards, property details, gallery" have nothing to apply to here (section 13.6).
- **The logo** `wwwroot/images/BeautifulDayRealty_logo.webp` is byte-identical to the package's `logo-original.webp`. It stays the JSON-LD `logo` and the fallback Open Graph image in every theme.
- **Email** has no dependency on the site stylesheet. Themes do not touch it.

## 2. Decisions

| # | Decision |
| --- | --- |
| T-1 | A theme is a **code-defined** `ThemeDefinition` in a `ThemeRegistry`. Stable ids `classic` and `signature`. The database stores only the id of the chosen theme |
| T-2 | The chosen theme is one `ContentBlock` row, key **`site.theme`**. **No migration, no schema import.** A missing, blank or unknown value means Classic. Nothing is seeded, so a deploy never activates anything |
| T-3 | **Classic is frozen.** `site.css` is not edited (pinned by hash). Classic markup stays in the files it is in today; rendered Classic HTML is pinned by golden files, and Classic screenshots by a baseline, both captured before any S12 code change |
| T-4 | **One theme stylesheet per page, never two.** Signature's stylesheet is linked instead of `site.css`, and every one of its rules is additionally scoped under the body class `.bdr-signature` (as in the reference). Classic pages never receive it |
| T-5 | Pages (`Components/Pages`) hold the business logic and are **never duplicated or branched per theme**. A theme changes the site through (a) its stylesheet, (b) its own layout (header, footer, shell) and (c) **markup overrides** of a fixed list of presentational shared components |
| T-6 | A markup override **inherits** the component it replaces: parameters and logic are shared by the type system, only the markup differs |
| T-7 | Admin and account pages are **always Classic** (unchanged styling). Themes apply to public pages only |
| T-8 | **Preview happens on the admin host**, for a signed-in admin only, switched on by a cookie that is honored nowhere else. `www` never varies by cookie, so preview cannot reach visitors, search engines or a cache |
| T-9 | Publishing is a plain confirm page with one sentence and two buttons. Switching back to Classic is one button with no confirm step |
| T-10 | **Logos are used exactly as supplied** (`logo-light.png`, `logo-dark.png`): copied byte-for-byte, never regenerated, redrawn or recolored. Classic keeps the original |
| T-11 | SEO output is theme-independent: URLs, canonical, Open Graph, JSON-LD, sitemap and robots do not read the theme |
| T-12 | The reference's quick search is **not built**. Its place is taken by a row of the existing request and search links (section 13.3) |

## 3. Theme registry

New folder `src/BeautifulDay.Web/Themes/` (plain C#).

```csharp
namespace BeautifulDay.Web.Themes;

/// <summary>A font file to preload. HomeOnly: preload on "/" only.</summary>
public sealed record ThemeFont(string Asset, bool HomeOnly = false);

public sealed record ThemeDefinition
{
    public required string Key { get; init; }            // ^[a-z0-9-]{1,50}$ ; stored in the database
    public required string DisplayName { get; init; }    // shown in admin
    public required string Description { get; init; }    // one plain sentence for the admin card
    public required string Stylesheet { get; init; }     // asset path
    public required Type Layout { get; init; }           // a LayoutComponentBase
    public required string ThemeColor { get; init; }     // <meta name="theme-color">
    public string? BodyClass { get; init; }              // null: <body> has no class attribute
    public IReadOnlyList<ThemeFont> FontPreloads { get; init; } = [];
    public IReadOnlyDictionary<Type, Type> Overrides { get; init; } = new Dictionary<Type, Type>();
    public required string PreviewImage { get; init; }   // admin card picture, asset path
    public int PreviewWidth { get; init; } = 1200;
    public int PreviewHeight { get; init; } = 750;
}

public sealed class ThemeRegistry
{
    public const string DefaultKey = "classic";
    public ThemeRegistry(IEnumerable<ThemeDefinition> themes);
    public IReadOnlyList<ThemeDefinition> All { get; }            // Classic first, then registration order
    public ThemeDefinition Default { get; }
    public ThemeDefinition? Find(string? key);                    // trims, lower-cases (invariant); null when unknown
    public ThemeDefinition Resolve(string? key) => Find(key) ?? Default;
}
```

- Registration in `Program.cs`: `AddSingleton(ClassicTheme.Definition)`, `AddSingleton(SignatureTheme.Definition)`, `AddSingleton<ThemeRegistry>()`. Tests can add a fake theme the same way. A future theme is one definition, one stylesheet, one folder of components and one registration line.
- The constructor **throws** (the app refuses to start; tests fail) when: no theme has key `classic`; two share a key; a key is malformed; `Layout` is not a `LayoutComponentBase`; an override's key type is not in `ThemedComponents.Overridable`; an override's value type is not a subclass of its key type.

```csharp
public static class ClassicTheme
{
    public static readonly ThemeDefinition Definition = new()
    {
        Key = "classic", DisplayName = "Classic",
        Description = "The original black, silver and ivory design.",
        Stylesheet = "css/site.css", Layout = typeof(Components.Layout.MainLayout), ThemeColor = "#000000",
        FontPreloads = [new("fonts/cormorant-garamond.woff2"), new("fonts/dm-sans.woff2"), new("fonts/cormorant-garamond-italic.woff2", HomeOnly: true)],
        PreviewImage = "images/themes/classic.webp",
    };
}

public static class SignatureTheme
{
    public static readonly ThemeDefinition Definition = new()
    {
        Key = "signature", DisplayName = "Signature — Evergreen & Gold",
        Description = "Evergreen and gold on warm ivory, with large photographs and serif headlines.",
        Stylesheet = "css/themes/signature.css", Layout = typeof(Components.Themes.Signature.SignatureLayout), ThemeColor = "#203e36",
        BodyClass = "bdr-signature",
        FontPreloads = [new("fonts/playfair-display.woff2"), new("fonts/dm-sans.woff2")],   // Playfair line removed if the font is not approved (13.2)
        Overrides = new Dictionary<Type, Type>
        {
            [typeof(Hero)] = typeof(Components.Themes.Signature.SignatureHero),
            [typeof(ImageTile)] = typeof(Components.Themes.Signature.SignatureImageTile),
            [typeof(ClosingBand)] = typeof(Components.Themes.Signature.SignatureClosingBand),
        },
        PreviewImage = "images/themes/signature.webp",
    };
}
```

### 3.1 Where a theme's files live

| Kind | Classic (unchanged locations) | Signature |
| --- | --- | --- |
| Definition | `Themes/ClassicTheme.cs` | `Themes/SignatureTheme.cs` |
| Stylesheet | `wwwroot/css/site.css` | `wwwroot/css/themes/signature.css` |
| Layout, header, footer, overrides | `Components/Layout/*`, `Components/Shared/*` | `Components/Themes/Signature/*` |
| Fonts | `wwwroot/fonts/` | `wwwroot/fonts/` (shared folder; DM Sans is the same file) |
| Images | `wwwroot/images/` | `wwwroot/images/themes/signature/` ; admin card pictures `wwwroot/images/themes/{key}.webp` |

All under `/css/`, `/fonts/`, `/images/`, which the admin host already serves. No new top-level static folder.

## 4. Storing and resolving the active theme

### 4.1 Storage (`Themes/ThemeSettings.cs`)

```csharp
public static class ThemeSettings
{
    public const string Key = "site.theme";
    public static bool IsAdminOnlyKey(string key) => key == Key;
    public static string? Stored(SiteSnapshot snap) => snap.Block(Key);
    /// Validates the key against the registry (throws on unknown), upserts the row, then content.Invalidate(). The only writer.
    public static Task SaveAsync(IDbContextFactory<SiteDbContext> factory, SiteContent content, ThemeRegistry registry, string themeKey);
}
```

- The generic Content screen must not list this row: in `ContentGroups.razor` and the two queries in `ContentEdit.razor`, next to `SiteNotice.IsAdminOnlyKey`, add `&& !ThemeSettings.IsAdminOnlyKey(...)`.
- No seed entry and no content-update set. Absent row = Classic.
- Pending-schema behavior: none needed; `ContentBlocks` exists in every deployed database.

### 4.2 Resolution

```csharp
public sealed record ThemeChoice(ThemeDefinition Theme, ThemeDefinition Active, bool IsPreview);

public sealed class ThemeResolver(ThemeRegistry registry, SiteContent content, ILogger<ThemeResolver> log)   // singleton
{
    public Task<ThemeChoice> ResolveAsync(HttpContext? http);   // never throws
}

public sealed class ThemeContext   // scoped: one per request
{
    public ThemeChoice Choice { get; set; }   // Classic / Classic / false until App.razor sets it
    public ThemeDefinition Current => Choice.Theme;
}
```

`ResolveAsync`, in order:

1. `Active = registry.Resolve(ThemeSettings.Stored(snapshot))`. Reading the snapshot throws (database down): `Active` = Classic. A non-blank unknown value: Classic, and one warning logged per process per value.
2. Path under `/admin` or `/account`: Classic, not a preview (T-7).
3. `http.Items[ThemePreview.ItemKey]` holds a `ThemeDefinition` (set only by the preview middleware, section 8): that theme, `IsPreview = true`.
4. Otherwise `Active`.

### 4.3 `App.razor` and `Routes.razor`

`App.razor` resolves the theme in `OnInitializedAsync`, stores it in `ThemeContext`, and renders the document only afterwards (the whole document is inside `@if (choice is not null)`), so no child is created before the theme is known. Changes inside the document, everything else as today:

```razor
<meta name="theme-color" content="@theme.ThemeColor" />
...
@foreach (var font in theme.FontPreloads)
{
    if (!font.HomeOnly || HttpContext?.Request.Path == "/")
    {
        <link rel="preload" href="@Assets[font.Asset]" as="font" type="font/woff2" crossorigin />
    }
}
<link rel="stylesheet" href="@Assets[theme.Stylesheet]" />
@if (choice.IsPreview)
{
    <link rel="stylesheet" href="@Assets["css/preview-bar.css"]" />
    @* plus <meta name="robots" content="noindex"> when the existing block did not already emit one *@
}
...
<body class="@theme.BodyClass">
    <Routes />
    @if (choice.IsPreview) { <ThemePreviewBar /> }
</body>
```

For Classic the emitted document is the same as today: same elements, same order, no `class` on `<body>` (a null attribute is not rendered). `Routes.razor` injects `ThemeContext` and uses `DefaultLayout="@Theme.Current.Layout"`. Admin pages keep their explicit `@layout AdminLayout`.

## 5. Theme-specific markup without duplicating logic

### 5.1 Layout

A theme layout renders, in this order: `<SkipLink />`, `<NoticeBar />`, the theme's header, `<main id="main" tabindex="-1">@Body</main>`, the theme's footer. Header and footer are the theme's own components but take their data from the shared sources and copy no rule:

- navigation through `SiteNavItems` and `ILiveRoutes` (a link to a route that is not live is never rendered);
- firm facts through `<NapBlock>` (still the only place the name, address, phone and email are rendered) and `SiteSettings`, with the same blank-hides-it rules as `SiteFooter`. **No phone number, address or email literal appears in any Razor file** (existing guard tests cover the new folder).

`MainLayout`, `SiteHeader`, `SiteFooter`, `SiteNav` are Classic's and are not edited.

### 5.2 Overridable shared components

`Themes/ThemedComponents.cs`:

```csharp
public static readonly IReadOnlySet<Type> Overridable = new HashSet<Type> { typeof(Hero), typeof(ImageTile), typeof(ClosingBand) };
```

**Never overridable** (shared logic, SEO or security): `PageHead`, `JsonLd`, `Breadcrumbs`, `LeadForm`, `SearchLink`, `ExternalLink`, `Cta`, `NapBlock`, `RichText`, `HeadlineText`, `NoticeBar`, `SkipLink`, every page, everything in `Components/Admin`. Adding a presentational component to the list later is one line plus the wrapper below.

`Components/Shared/ThemedComponentBase.cs`:

```csharp
public abstract class ThemedComponentBase : ComponentBase
{
    [Inject] private ThemeContext Theme { get; set; } = default!;
    protected Dictionary<string, object?> Forwarded { get; private set; } = [];
    /// The active theme's replacement for this exact component type, or null (render the built-in markup).
    protected Type? ThemeOverride => Theme.Current.Overrides.GetValueOrDefault(GetType());

    public override Task SetParametersAsync(ParameterView parameters)
    {
        Forwarded = parameters.ToDictionary().ToDictionary(p => p.Key, p => (object?)p.Value);
        return base.SetParametersAsync(parameters);
    }
}
```

`Hero.razor`, `ImageTile.razor` and `ClosingBand.razor` get `@inherits ThemedComponentBase` and their existing markup is wrapped, **otherwise untouched**:

```razor
@if (ThemeOverride is { } replacement)
{
    <DynamicComponent Type="replacement" Parameters="Forwarded" />
}
else
{
    ...the existing markup, unchanged...
}
```

A replacement is written `@inherits Hero` (and so on). Because the lookup uses the exact runtime type, a replacement never dispatches again. Members the replacement markup needs change from `private` to `protected` (`Hero`: `src`, `srcSet`, `sizes`, `width`, `height`, `alt`, `focusClass`, `HasImage`; `ImageTile`: nothing beyond its parameters); no other change to their `@code`.

Guard-tested rules: an overridable component declares no `[CascadingParameter]`; a replacement declares no new `[Parameter]`.

### 5.3 What a page may and may not do

No page, and no component outside `Components/Themes/`, tests the theme. Guard test: `ThemeContext` is injected only by `App.razor`, `Routes.razor`, `ThemedComponentBase`, `ThemePreviewBar` and files under `Components/Admin`; the strings `bdr-signature` and `ThemeContext` appear in no file under `Components/Pages`.

## 6. Stylesheets and isolation

- One theme stylesheet per public page (T-4). `site.css` is frozen. `signature.css` is complete on its own: its own `@font-face` rules, its own tokens, no `@import`.
- **Double isolation for Signature**: (1) the file is linked only when the theme is Signature; (2) every style rule's selector starts with `.bdr-signature` (tokens are declared on `.bdr-signature`, as in the reference). Guard test: every selector in `signature.css` outside `@font-face` starts with `.bdr-signature`.
- **Class contract.** Shared components and pages emit a fixed vocabulary (`container`, `section`, `reading`, `surface-linen`, `surface-ink`, `surface-dark`, `button`, `button--secondary`, `actions`, `eyebrow`, `hero…`, `tile…`, `tile-grid…`, `split-feature…`, `story`, `breadcrumbs`, `faq…`, `steps`, `resource-links`, `link-rule-list`, `field…`, `lead-form…`, `error-summary`, `choice`, `hp`, `notice-bar…`, `storm-pointer`, `trust-strip`, `guide__…`, `nap…`, `agent-profile__…`, `contact-panel…`, `draft-marker`, `section-intro`, `section-more`, `rental-line`, `visually-hidden`, `skip-link`, `focal`, `fx-*`, `fy-*`). `signature.css` must style every one that still reaches the page. Surface names are roles: Signature decides what `surface-linen` (quiet band) and `surface-ink` / `surface-dark` (dark band) look like. Guard test in 10.2.
- Signature's own components use the **reference's class names** (`wrap`, `nav`, `links`, `btn`, `gold`, `outline`, `hero`, `copy`, `quick`, `cards`, `tile`, `photo`, `body`, `dark`, `split`, `center`, `footergrid`). Where a contract class means the same thing, both names share one rule (`.container, .wrap`; `.button, .btn`; `.tile-grid, .cards`; `.surface-ink, .surface-dark, .dark`).
- The stylesheet guard tests run over every registered theme's file: no absolute URL; no color literal outside the token block; `font-family` only in `@font-face` and tokens; at most 35 KB gzipped; a `prefers-reduced-motion: reduce` block that removes transitions and animations; a print block equivalent to Classic's. The "tokens equal the v3 reference" test stays Classic-only; a new test pins Signature's five reference tokens (13.1).
- Fonts: self-hosted WOFF2 with the license text beside them; `font-display: swap`; at most 160 KB of font files **per theme**.
- `css/preview-bar.css` (new, tiny) styles only `.preview-bar` and is linked only on preview responses.
- Every stylesheet, font preload and new image is referenced through `@Assets["…"]`, as `site.css` is today, so each theme file has its own fingerprinted URL.

## 7. Logos

| File | What | Use |
| --- | --- | --- |
| `wwwroot/images/BeautifulDayRealty_logo.webp` | The original. **Never modified** (existing byte-for-byte test stays) | Classic header and footer; JSON-LD `logo` and fallback Open Graph image in every theme |
| `wwwroot/images/themes/signature/logo-light.png` | Byte-for-byte copy of the package's `assets/logo-light.png` (1532 x 768, transparent; gold key, evergreen lettering) | Signature header and any ivory or white surface |
| `wwwroot/images/themes/signature/logo-dark.png` | Byte-for-byte copy of `assets/logo-dark.png` (1532 x 768, transparent; gold key, ivory lettering) | Signature footer and any dark surface |

- Markup always carries `width="1532" height="768"`; CSS sets only the width (190 px header, 220 px footer; 150 px header at phone width), so the original aspect ratio is kept. Header logo: `alt="Beautiful Day Realty, LLC"` inside the home link (`aria-label="Beautiful Day Realty, home"`, as Classic). Footer logo: `alt=""`, `loading="lazy"`.
- No script, no generated variant. Guard test: the two files equal `docs/BDR-Signature/assets/` byte for byte.
- Note for the owner (section 15): each PNG is about 150 KB, far larger than needed at 190 px.

## 8. Preview before publishing

### 8.1 How it works

- Cookie **`.BeautifulDay.ThemePreview`**: value = a theme id. `HttpOnly`, `Secure` (same policy as the admin cookie), `SameSite=Lax`, `Path=/`, host-only, `Max-Age` 2 hours. Not secret and not signed: it is honored only together with a valid admin sign-in, on an admin host, and only when it names a registered theme.
- New middleware `UseThemePreview(config)` **immediately before** `UseAdminOnlyHostGate`. Per request:
  1. Cookie absent, or request host not in `Admin:Hosts`: do nothing. (On `www` the cookie is ignored even if forged.)
  2. Path under `/admin`, `/account`, `/internal`, or `/sitemap.xml`, `/robots.txt`, `/healthz`, or a static prefix (`/css/`, `/fonts/`, `/images/`, `/media/`): do nothing.
  3. `registry.Find(cookie)` is null: delete the cookie, do nothing.
  4. `await context.AuthenticateAsync(IdentityConstants.ApplicationScheme)` fails, or the principal is not in role `Admin`: do nothing.
  5. Otherwise `context.Items[ThemePreview.ItemKey] = theme`, and on response start set `Cache-Control: no-store` and `X-Robots-Tag: noindex, nofollow`.
- `UseAdminOnlyHostGate`: when the item is set, a path it would have answered with 404 is let through **for GET and HEAD**; any other method on such a path answers `303 See Other` to the same path (a form sent from inside a preview saves nothing and mails nothing). Without the item the gate behaves exactly as today.
- Development has one host (`localhost` is both), so the gate is not involved; cookie plus sign-in switches the theme, and forms work normally.
- Canonical and JSON-LD on a previewed page still name `www`; correct and harmless (the response is `noindex`, `no-store`, behind sign-in).

### 8.2 Endpoints (`Themes/ThemeEndpoints.cs`, `app.MapThemePreview()`)

Plain form posts handled like `/account/logout`: `.DisableAntiforgery()` on the route with `IAntiforgery.ValidateRequestAsync` inside (failure: 400), plus `.RequireAuthorization(p => p.RequireRole(AdminDefaults.Role))`. Under `/admin`, so admin-host-only and `no-store`.

| Endpoint | Field | Does | Answers |
| --- | --- | --- | --- |
| `POST /admin/appearance/preview` | `theme` | Unknown id: 303 to `/admin/appearance`. Otherwise sets the cookie | 303 to `/` |
| `POST /admin/appearance/preview/stop` | | Deletes the cookie | 303 to `/admin/appearance` |

### 8.3 The preview bar (`Components/Shared/ThemePreviewBar.razor`)

Rendered by `App.razor` after `<Routes />` only when `IsPreview`. `<aside class="preview-bar" aria-label="Theme preview">`, `position: sticky; bottom: 0`. System fonts and its own colors (in `preview-bar.css`), so it looks the same over every theme; AA contrast; visible focus ring.

- Previewing a theme not in use: **"Preview of {DisplayName}. Only you can see this. Visitors still see {Active.DisplayName}. Forms do not send from a preview."**, a link **"Use this theme"** to `/admin/appearance/use/{key}`, and the close button.
- Previewing the theme in use: **"This is {DisplayName}, the theme visitors see now."** and the close button.
- Close: `<form method="post" action="/admin/appearance/preview/stop">` with `<AntiforgeryToken />` and a button **"Close preview"**.

## 9. Admin: Appearance

Add `("/admin/appearance", "Appearance")` to `AdminLayout.Links` after "Site settings". Both pages: `@layout AdminLayout`, `[Authorize(Roles = AdminDefaults.Role)]`, `@inherits AdminPageBase`. New rules go in `admin.css` with existing tokens only (no new color); nothing else in admin changes. No jargon on these screens (no "CSS", "cache", "cookie", "deploy", "registry").

### 9.1 `Appearance.razor`, route `/admin/appearance`

```text
Appearance                                                      (h1)
Choose how the website looks to visitors. Your words, photographs, team and forms stay the same.   (p.lede)
[after a change, SavedNotice: "Saved. The website now uses {Active.DisplayName}."  + link "View the website" (Site:CanonicalOrigin)]
Visitors see: {Active.DisplayName}.                             (p.status)

[only when the theme in use is not Classic]
  form (post, formname appearance-classic):  button.button--secondary  "Switch back to Classic"

ul.theme-cards — one li.theme-card per registry.All, Classic first:
   img   card picture (PreviewImage, width/height from the definition, alt "")
   h2    {DisplayName}
   [in use]  p.theme-card__current  <strong>In use now</strong>
   p     {Description}
   div.actions
      form method="post" action="/admin/appearance/preview" target="_blank"
          AntiforgeryToken, hidden theme={Key}
          button.button--secondary  "Preview" + visually hidden " {DisplayName} (opens in a new tab)"
      [not in use]  a.button href="/admin/appearance/use/{Key}"  "Use this theme" + visually hidden ": {DisplayName}"
```

- The active card also has class `theme-card--current` (thicker border in an existing token): state is shown by text and shape, never color alone.
- An unknown stored value behaves as Classic in use; nothing alarming is shown.
- "Switch back to Classic": `ThemeSettings.SaveAsync(…, "classic")`, delete the preview cookie, log (9.2), `RedirectSaved("/admin/appearance")`. One click, no confirm page.

### 9.2 `AppearanceUse.razor`, route `/admin/appearance/use/{Key}`

Modeled on `TeamHide.razor`. Unknown id: `Nav.NotFound()`. Already in use: redirect to `/admin/appearance`.

```text
Appearance / {DisplayName}                                      (breadcrumb, as on TeamHide)
Use {DisplayName}?                                              (h1)
Visitors will see this theme right away. You can switch back at any time.
form (post, formname appearance-use), AntiforgeryToken:
   button  "Yes, use this theme"        a.button--secondary  "Cancel" -> /admin/appearance
```

Handler: `ThemeSettings.SaveAsync` (validates the id against the registry again at post time), delete the preview cookie, log at Information `Theme changed from {Old} to {New} by {User}` (the audit record, together with the row's `UpdatedUtc`), `RedirectSaved("/admin/appearance")`. Two admins choosing at once: last write wins; both see the result on the Appearance page.

### 9.3 Card pictures

`wwwroot/images/themes/classic.webp` and `signature.webp`: 1200 x 750 real screenshots of the top of the home page at desktop width, under 120 KB each, captured with the Playwright browser of the A11y project by a test that runs only when `BDR_CAPTURE_THEME_PREVIEWS=1`, then committed.

## 10. Tests

### 10.1 Classic is unchanged (first, before any other S12 code)

- Run the whole existing suite and record the result.
- **`ClassicGoldenTests`** (`BeautifulDay.Tests`): with everything published (the preparation of the A11y `FullSiteFactory`, moved to a helper both projects call), GET every public route in section 13.5 and compare normalized HTML to `Fixtures/classic-golden/{name}.html`. Normalization: collapse whitespace runs, drop whitespace between tags, replace antiforgery and lead-form token values, asset fingerprints and `/media/{32 hex}` names with fixed placeholders. `BDR_UPDATE_GOLDEN=1` rewrites the fixtures. **They are generated and committed from the untouched code** and not regenerated during S12 without the architect's agreement.
- **`Site_css_is_frozen`**: SHA-256 of `wwwroot/css/site.css` equals a constant recorded at the start (file is 20,317 bytes today).
- **Classic screenshot baseline** (`BeautifulDay.A11y`, runs when `BDR_VISUAL=1`): full-page screenshots of every route in 13.5 at **390, 768 and 1440 px** wide, saved to `tests/BeautifulDay.A11y/Baseline/classic/{route}-{width}.png` from the untouched code (committed). The same test afterwards compares fresh Classic screenshots to the baseline on the same machine: at most 0.1% of pixels may differ per image; any larger difference is a failure to report, not to re-baseline.
- Existing original-logo byte test stays.

### 10.2 Unit and guard tests

- `ThemeRegistry`: Classic first; ids are exactly `classic` and `signature`; `Find` trims and ignores case; `Resolve` of null, blank, `"nope"` and a 500-character string is Classic; the constructor rejects each invalid case in section 3.
- `ThemedComponents`: each overridable type derives from `ThemedComponentBase` and declares no cascading parameter; every override is a subclass of its key and adds no parameter.
- Stylesheet guards of section 6 for every theme; Signature selector-scope test; Signature token test (13.1); **class contract test**: every class in a `class="…"` attribute under `Components/Shared`, `Components/Pages`, `NoticeBar.razor`, `SkipLink.razor` that has a rule in `site.css` also has a rule in `signature.css`, unless listed in a `SignatureTheme.UnusedContractClasses` constant with a comment naming the override that removed it.
- Guards: theme tested only in the allowed files (5.3); `site.theme` absent from `content.json` and `content-updates.json`; hidden from the Content list and editor; no file under `Components/Themes` contains a phone-shaped literal, a street address, an inline `style`, `<script`, or `fonts.googleapis`; `signature.css` contains no `@import`.
- Logos: the two PNGs equal the package copies byte for byte; Signature markup references them with `width="1532" height="768"`.
- Fonts: per-theme budget; `playfair-display.woff2` (when present) is WOFF2 and has its OFL text.

### 10.3 Integration tests

Default and fallback:

- Fresh database: public pages link `site.css`, use `MainLayout`, `<body>` has no class. `site.theme` = `"does-not-exist"`, blank, or `" Signature "` with odd casing: unknown gives Classic with 200; the last resolves to Signature.
- `site.theme = signature`: every route in 13.5 answers its usual status; `<body class="bdr-signature">`; links `css/themes/signature.css` and **not** `site.css`; `/admin` pages still link `site.css` + `admin.css` and have no body class.

Nothing but the look changes (run for both themes, compare Signature to Classic):

- Canonical, Open Graph tags, every JSON-LD block, `/sitemap.xml`, `/robots.txt` and each page `<title>` are identical.
- One `h1` and ordered headings on every route; skip link first, target `#main`.
- Each of the four forms: a valid post saves the same lead, queues the same outbox mail and redirects to the same thanks page; an invalid post shows the same messages with the same ids; antiforgery, honeypot, rate limit and body-size rules answer the same.
- Hide-when-blank and live-route rules: unverified phone not rendered anywhere (header, footer, closing band); unpublished page not linked in the Signature header, footer or quick links; no agent card without an approved portrait; no `<img>` without a `src`; no empty image block.
- With no search address configured the Signature home page contains no link to a search host and no search form (the quick links are plain links); with one configured, the search links equal Classic's `SearchLink` output.

Appearance, publish, rollback:

- Appearance needs sign-in; lists Classic then Signature; exactly one "In use now"; no "Use this theme" on the active card; "Switch back to Classic" only when Signature is active.
- Confirm page: unknown id 404; post without token 400; valid post stores the id, the next public request shows the theme at once, the preview cookie is cleared, a log entry is written.
- Persistence: the choice survives a new factory on the same database (restart). Rollback: one-click switch back stores `classic` and the next request is Classic and equals the golden files.

Preview (production-style factory, `www` + admin host):

- `www` + forged preview cookie: published theme, headers unchanged.
- Admin host, public path: no cookie 404; cookie but signed out 404; unknown id 404 and cookie deleted.
- Admin host, signed in, valid cookie: `GET /` and `GET /buy` are 200 in the previewed theme with the preview bar, `Cache-Control: no-store`, `X-Robots-Tag` with `noindex`; `POST /contact` is 303 and no lead is saved; `/sitemap.xml` and `/internal/diag` behave as without preview. Meanwhile `www` still serves the published theme (isolation).
- Preview endpoints: no token 400; signed out redirect to sign-in; on `www` 404. "Close preview" deletes the cookie; the admin host answers 404 for public paths again.

### 10.4 Accessibility and visual (`tests/BeautifulDay.A11y`)

All of these are theories over `ThemeRegistry.All` (the factory writes `site.theme` first). Classic must give exactly today's results.

- **axe**: zero violations on every route in 13.5, at **390, 768 and 1440 px**, including the forms in their error state, the notice bar and storm pointer active, and the previewed home page with the preview bar. Plus `/admin/appearance` and the confirm page.
- **Reflow**: no horizontal scrolling at 320, 390, 768 and 1440 px on every route; at 390 px the header, hero buttons, quick links, cards, split sections and footer are single-column.
- **Keyboard and focus**: tab order on home is skip link, notice link, logo, navigation, hero buttons, quick links, then content in DOM order; every focused element shows an outline at least 3 px whose color measures at least 3:1 against the surface behind it (sampled on ivory, white, evergreen, the hero photograph and the footer); a card's whole surface is clickable but exposes exactly one link; target size at least 44 x 44 px for navigation links and buttons at 390 px.
- **Contrast**: the computed pairs in 13.1 are asserted as numbers in a unit test; hero text is sampled against the rendered photograph plus scrim at 390 and 1440 px (at least 4.5:1 at the text's bounding box corners), as the existing V3 evidence tests do for Classic.
- **Reduced motion**: with `prefers-reduced-motion: reduce` emulated, no element on home has a non-zero transition or animation duration.
- **Forms**: each form filled and sent by keyboard only at 390 px in both themes reaches its thanks page; the error summary receives focus on a failed post.
- **Signature screenshots** at the three widths are saved as evidence for the slice report (not a pass/fail baseline in this slice).

Manual pass recorded in the slice report for Signature: 200% text, 400% zoom, a screen reader on home, a form page and an agent profile, print preview of a guide.

## 11. Caching and going live with a switch

- **HTML** is never cached at Cloudflare. A theme switch needs no purge. Never add a "Cache Everything" rule.
- **Visitors see the change immediately**: publishing invalidates the snapshot in the one IIS process that serves the site (60 seconds at worst if it ever runs as more than one).
- **Static files**: each theme's stylesheet, fonts and images have their own fingerprinted URLs.
- **Preview**: `no-store`, `noindex`, admin host only, sign-in required, never on `www`.
- **Rollback safety**: an older build that does not know the stored id shows Classic; a build from before S12 ignores the row.
- **Deploy**: no schema import, no configuration key. Runbook line: "Themes: nothing to import. Classic stays in use until the owner chooses otherwise under Appearance."

## 12. Signature: fonts

- **Body: DM Sans** — the file already self-hosted (`fonts/dm-sans.woff2`); no new download.
- **Headings: Playfair Display** (SIL OFL 1.1), upright only, weight 400 used (the file may be the variable Latin subset; declare the range the file really contains, expected `400 900`). Source, a one-time download **that needs the owner's OK** (section 15): the Latin WOFF2 Google Fonts serves for the family, or `ofl/playfairdisplay` in the `google/fonts` repository subset to Latin and converted with a throwaway tool. Saved as `wwwroot/fonts/playfair-display.woff2` with `OFL-PlayfairDisplay.txt` beside it. No italic file: Signature sets `em { font-style: normal }` everywhere (the italic last line is a Classic device).
- **If the font is not approved or cannot be obtained**: ship without it. The stack `'Playfair Display', Georgia, 'Times New Roman', serif` then falls to Georgia; remove the Playfair `@font-face` and preload. Record which path was taken in the slice report.
- Never a request to a font service. `html { font-synthesis: none }` equivalent on `.bdr-signature`.

## 13. Signature: visual specification

Source of truth for values: `docs/BDR-Signature/signature.css`. Start `wwwroot/css/themes/signature.css` from that file (minus the `@import`), keep its values, and extend it as below. Where this section gives a number the reference does not have, it is an addition; where it differs from the reference, the difference is listed in 13.7.

### 13.1 Tokens (declared on `.bdr-signature`)

| Token | Value | Use |
| --- | --- | --- |
| `--green` | `#203e36` | Dark bands, primary buttons, links on hover. **Reference** |
| `--gold` | `#c7a56b` | Gold buttons, rules, decoration. Never text on ivory or white (2.2:1). **Reference** |
| `--ivory` | `#faf7ef` | Page canvas; text on dark. **Reference** |
| `--ink` | `#292d2b` | Text. **Reference** |
| `--line` | `#ddd6c8` | Hairlines and card borders (decorative only). **Reference** |
| `--white` | `#fff` | Cards, form panels, the team band |
| `--green-deep` | `#172f29` | Footer (reference literal) |
| `--green-ink` | `#182e27` | Text on gold buttons (reference literal) |
| `--gold-light` | `#e1c48d` | Eyebrows, small accents and focus ring on dark (reference literal) |
| `--focus` | `#a47735` | Focus ring on ivory and white (reference literal) |
| `--photo-bg` | `#d5d9cf` | Behind a photograph while it loads (reference literal) |
| `--scrim-a`, `--scrim-b` | `#0d1f19e0`, `#0d1f1938` | Hero gradient, left to right (reference `rgba(13,31,25,.88)` and `.22`) |
| `--scrim-m` | `#0d1f19c7` | Hero scrim at phone width (addition) |
| `--shadow`, `--shadow-hover` | `0 12px 40px #203e361a`, `0 10px 30px #203e3620` | Quick links card and form panel; card hover (reference) |
| `--field-border` | `#767064` | Borders of inputs (addition: 4.9:1 on white; `--line` is 1.4:1 and fails the 3:1 rule for form controls) |
| `--line-on-dark` | `#faf7ef33` | Hairlines on dark |
| `--error`, `--success` | `#a12626`, `#245b38` | As Classic |
| `--serif` | `'Playfair Display', Georgia, 'Times New Roman', serif` | h1 to h3, FAQ summaries |
| `--sans` | `'DM Sans', Arial, sans-serif` | Everything else |
| `--wrap` | `min(1320px, 90%)` | Content width (reference) |
| `--section` | `90px` (≤ 760 px: `55px`) | Section padding (reference) |
| `--reading` | `68ch` | Narrow text column |

Pairs to assert (WCAG AA): ink on ivory ≥ 12:1; ink on white ≥ 13:1; ivory on green ≥ 10:1; ivory on green-deep ≥ 12:1; white on green ≥ 11:1; gold-light on green ≥ 6.5:1; gold on green ≥ 4.5:1 (allowed for text ≥ 14 px bold); green-ink on gold ≥ 5.5:1; focus on ivory ≥ 3:1; gold-light on green and on green-deep ≥ 3:1; field-border on white ≥ 3:1; error on white ≥ 4.5:1. The implementer computes the exact figures and writes them into the test.

### 13.2 Type, buttons, surfaces, motion

- **Body**: `16px/1.65 var(--sans)`, ink on ivory. `p { margin: 0 0 1rem }`. Links: `color: inherit`, underlined in running text (`text-underline-offset: 4px`), not underlined in navigation and cards.
- **Headings**: serif, weight 400, line-height 1.12, margin `0 0 20px`, `overflow-wrap: anywhere`. h1 on the home hero `clamp(3rem, 6.5vw, 6.5rem)`, letter-spacing `-.045em`. h1 everywhere else `clamp(2.4rem, 4.6vw, 4.4rem)`, `-.04em`. h2 `clamp(2rem, 4vw, 3.8rem)`, `-.035em`. h3 `1.8rem`. Inside cards h3 is `1.5rem` when the grid has four columns.
- **Eyebrow** (`.eyebrow`): 12 px, 700, uppercase, letter-spacing `.2em`, margin-bottom 18 px; ink on light, `--gold-light` in the hero and on dark.
- **Buttons** (`.button, .btn`): inline-flex, min-height 48 px, padding `12px 25px`, `600 14px var(--sans)`, no radius, 1 px transparent border, no underline. Rectangular, restrained.

  | Context | `.button` (primary) | `.button--secondary` |
  | --- | --- | --- |
  | Ivory or white | green background, white text; hover `--green-deep` | transparent, ink text, 1 px ink border; hover green background, white text |
  | Hero and dark bands | **gold** background, `--green-ink` text; hover `--gold-light` | transparent, ivory text, 1 px ivory border; hover ivory background, green text |
  | Header | green, white text (the "Contact us" button) | |

  The context decides the color, so `Cta`, `SearchLink` and plain `a.button` in pages need no change. `.actions`: flex, gap 12 px, wrap, margin-top 28 px; hidden when it contains no link (as Classic). At ≤ 760 px buttons in `.actions` are full width.
- **Surfaces**: default ivory. `surface-linen` = **white** band with 1 px `--line` rules top and bottom. `surface-ink`, `surface-dark`, `.dark`, and the home story band (`.story`) = green background, ivory text, gold-light eyebrow, `--line-on-dark` rules. Two adjacent sections with the same surface: the second loses its top padding (as Classic).
- **Focus**: `outline: 3px solid var(--focus); outline-offset: 4px` on every focusable element; on dark bands, the hero, and the footer the outline color is `--gold-light`. `main:focus { outline: none }`. Skip link: white box, ink text, appears top-left on focus.
- **Motion**: `transition: color .2s, background-color .2s, border-color .2s, box-shadow .2s` on links, buttons, cards and summaries. No transforms, no parallax, no animation. A `prefers-reduced-motion: reduce` block sets all transitions and animations to none.
- **Breakpoints**: `≤ 760px` (reference: every grid becomes one column, section padding 55 px, split gap 25 px); `761–1023px` (four-card grids are two columns); header stacks at `≤ 900px` (13.3).
- **Print**: as Classic (white page, black text, no header navigation, forms and buttons hidden, link addresses printed, guide rules kept).

### 13.3 Shell and components

**Header** (`SignatureHeader.razor`), on ivory, 1 px `--line` rule under it:

```html
<header class="wrap nav">
  <a class="brand" href="/" aria-label="Beautiful Day Realty, home"><img src="…/logo-light.png" width="1532" height="768" alt="Beautiful Day Realty, LLC" /></a>
  <nav class="links" aria-label="Primary">
    <a href="/buy">Buy</a> <a href="/sell">Sell</a> <a href="/rentals">Rent</a> <a href="/our-team">Our Team</a> <a href="/communities">Communities</a>
    <a class="btn" href="/contact">Contact us</a>
  </nav>
</header>
```

- Items come from a new list `SiteNavItems.SignatureHeader` (keys `buy`, `sell`, `rentals`, `our-team`, `explore`) resolved with the existing rules: each only when live; `explore` is "Communities" → `/communities` when live, else "Guides" → `/guides`, else absent. "Contact us" only when `contact` is live. `aria-current="page"` on the current item (2 px underline). The existing `SiteNavItems.Header` and `HeaderAsync` are not changed.
- Layout: flex, space-between, gap 24 px, padding `18px 0`; logo 190 px wide; links 14 px, gap 24 px, each at least 44 px tall. **No disclosure menu**: at ≤ 900 px the header becomes a column (logo, then the links wrapping with a 12 px gap), as the reference does at phone width. Logo 150 px at ≤ 760 px.

**Notice bar** (shared component, styled): general notice = white band, ink text, `--line` rule; storm notice (`notice-bar--storm`) = green band, ivory text. 14 px, centered, padding `10px 0`.

**Hero** (`SignatureHero.razor`, inherits `Hero`). Three shapes:

1. *Home* (`Size == Large` with a photograph): `<section class="hero hero--home">` min-height 650 px (520 px at ≤ 760), flex, vertically centered, padding `90px 0 120px` (`65px 0 90px`), white text. The photograph is an `<img class="hero-image focal …">` (same `src`, `srcset`, `sizes`, dimensions, alt, `loading="eager" fetchpriority="high"` as Classic) absolutely filling the section with `object-fit: cover`; `::before` paints `linear-gradient(90deg, var(--scrim-a), var(--scrim-b))`; at ≤ 760 px a flat `--scrim-m`. Content: `.wrap > .copy` (max-width 800 px): eyebrow, `h1` (through `HeadlineText`, as Classic), lede (`font-size: 1.1875rem`), `.actions`.
   Directly after the section, still inside this component and only for the home shape, the **quick links** (replaces the reference's search form, T-12):

   ```html
   <nav class="wrap quick" aria-label="Quick links">
     <SearchLink Class="button">Search Homes</SearchLink>                       <!-- renders only when a search address is configured -->
     <Cta Href="/showing" Secondary="true">Request a Showing</Cta>              <!-- each renders only when its page is live -->
     <Cta Href="/home-valuation" Secondary="true">Request a Home Valuation</Cta>
     <Cta Href="/relocation-guide" Secondary="true">Request the Relocation Guide</Cta>
   </nav>
   ```

   White card, padding 26 px, `--shadow`, `position: relative; margin: -48px auto 0`, grid with equal columns (`repeat(auto-fit, minmax(200px, 1fr))`), gap 16 px, buttons full width of their cell; one column at ≤ 760 px. Hidden when it contains no link. The labels are the ones these links already carry elsewhere on the site; no new copy.
2. *Page with a photograph* (`Size == Normal` with a photograph): same construction, class `hero hero--page`, min-height 420 px (320 px), padding `70px 0`, h1 at the inner-page size, no quick links.
3. *Text* (no photograph; also thanks, 404 and error): `<section class="hero hero--text"><div class="wrap"><div class="copy">…</div></div></section>` on ivory, ink text, padding `70px 0 40px`, copy max-width 800 px. Buttons follow the light-surface colors.

   If the home page has no hero photograph it renders shape 3 plus the quick links with `margin-top: 0` (never an empty image block).

**Trust strip and storm pointer** (shared, styled): centered, 12 px uppercase, letter-spacing `.12em`, padding `22px 0`, ivory with a `--line` rule below; on home they follow the quick links, so the strip gets `margin-top: 40px`.

**Section intro** (shared, styled): eyebrow + h2 (+ text), max-width 760 px, margin-bottom 36 px, left-aligned; **centered** in the section that holds the service cards (`.section:has(.tile-grid--services) .section-intro`), as the reference's `.center`.

**Cards** (`SignatureImageTile.razor`, inherits `ImageTile`; grid = shared `TileGrid`, styled as `.cards`):

```html
<li class="tile [person]">            <!-- "person" when Ratio is 4/5 -->
  <img class="photo focal …" src srcset sizes width height alt loading="lazy" />
  <div class="body">
    <h3>Title</h3>
    [<p class="tile__text">…</p>] [<p class="tile__role">…</p>]
    <a class="tile__link" href>Label<span aria-hidden="true">&nbsp;→</span>[<span class="visually-hidden"> …</span>]</a>
  </div>
</li>
```

- Grid: gap 24 px, margin-top 36 px; three columns (reference); `tile-grid--services` with four cards is four columns from 1024 px and two from 761 to 1023 px; one column at ≤ 760 px.
- Card: white background, **ink text even inside a dark band**, no radius, no border on ivory (1 px `--line` border when it sits on the white band). `.photo`: `aspect-ratio: 4/3` (`4/5` for `.person`), `object-fit: cover`, `--photo-bg` behind. `.body` padding 26 px. Text 15 px; role line 13 px uppercase, letter-spacing `.12em`. Link 14 px / 600, no underline.
- The whole card is the click target without a second link: `.tile { position: relative }`, `.tile__link::after { content: ""; position: absolute; inset: 0 }`. Hover: `--shadow-hover`. Focus: the outline is drawn on the card (`.tile:has(.tile__link:focus-visible)`), not on the text link.
- Never rendered without a photograph (inherited rule).
- **Text cards** (shared `TextTile`, styled): white, 1 px `--line` border, 3 px gold top border, padding 26 px, same link treatment. `link-rule-list` (guide links): rows with a `--line` top rule, padding `18px 0`, 15 px / 600.

**Split feature** (page markup `split-feature`, styled as the reference's `.split`): two equal columns, gap 65 px (25 px and one column at ≤ 760 px), vertically centered; image `aspect-ratio: 5/4`, `object-fit: cover`; `split-feature--portrait` image `4/5`, max-width 520 px.

**Closing band** (`SignatureClosingBand.razor`, inherits `ClosingBand`; the reference's `#contact`):

```html
<section class="section dark closing-band">
  <div class="wrap split">
    <div><h2>…HeadlineText…</h2> [RichText body]</div>
    [<div class="actions">…</div>]
  </div>
</section>
```

Green band; left column heading and text, right column the actions (gold button first), left-aligned; one column at ≤ 760 px. The reference's phone and email lines are whatever the page already passes (home passes the call button only when the phone is verified, else the contact link).

**Footer** (`SignatureFooter.razor`), background `--green-deep`, ivory text, 14 px, padding `55px 0`:

```html
<footer>
  <div class="wrap footergrid">
    <div><img logo-dark.png width="1532" height="768" alt="" loading="lazy" /> <NapBlock Settings="settings" /></div>
    [<nav aria-label="Services"><p class="footer-title">Services</p><ul class="footer-list">…</ul></nav>]
    [<nav aria-label="Company">…</nav>]
    [<div><p class="footer-title">Follow</p>…ExternalLink…</div>]
  </div>
  [<div class="wrap footer-legal"> Equal Housing line, license line, <nav aria-label="Legal">Privacy Policy, Accessibility</nav> </div>]
</footer>
```

Same data, same conditions and same link lists as `SiteFooter` (`SiteNavItems.Services`, `.Company`, `.Legal`, the three social links, `EqualHousingText`, `LicenseText`). Grid `2fr 1fr 1fr` plus one more `1fr` when "Follow" exists, gap 30 px; one column at ≤ 760 px. Logo 220 px. Links ivory, underlined on hover, each at least 44 px tall at phone width. Legal row: `--line-on-dark` rule above, 13 px, `--gold-light` for the two statement lines. No copyright line is added (the site has none in data).

**Other shared pieces, styled only**

| Piece | Signature treatment |
| --- | --- |
| Breadcrumbs | `.wrap`, 13 px, padding `14px 0`, "/" separators; separators and links in ink; the current page is text, not a link |
| `ContentSection` (`.reading` column) | Text column `--reading` wide; h2 at section size; on `surface-linen` it is the white band |
| Steps | Ordered list, `::marker` serif 1.25rem in green; items separated by `--line` rules, padding `14px 0` |
| Resource links | Rows with `--line` top rule, 15 px / 600, arrow not added |
| FAQ | `details.faq` rows between `--line` rules; `summary` serif 1.35rem, min-height 48 px; answer in the text column |
| Lead form | The `.reading` block inside `.lead-form` becomes a white panel: padding 40 px (26 px at ≤ 760), `--shadow`, max-width 680 px. Labels 13 px / 600; inputs, selects, textareas full width, padding 12 px, min-height 48 px, 1 px `--field-border`, white, no radius; hints 13 px; error text `--error` 600; error summary white with 2 px `--error` border; radio and checkbox 24 px; `.hp` stays off-screen; submit is the primary button |
| Contact panel | White band (`surface-linen`), `NapBlock` 16 px, call button primary |
| Guide article | Header and body in the text column; meta 13 px; notice with a 3 px gold left rule; h2 `2.2rem`, h3 `1.5rem` inside the article |
| Agent profile | `split-feature--portrait` on ivory; h1 inner-page size; role 13 px uppercase; license line 14 px; areas section on the white band, list in two columns from 761 px |
| Draft marker | Dashed `--field-border` border, 13 px (Development only) |

### 13.4 Home page, top to bottom

The page file `Home.razor` is unchanged; the order and conditions are its own. Under Signature it reads:

| # | Existing section | Signature look | Reference block |
| --- | --- | --- | --- |
| 1 | Hero (`home.1.*`, hero photograph) + buttons "Explore properties" (search link when configured, else `/buy`) and "Meet our team" | Home hero; first button gold, second outline | `.hero` |
| 2 | (inside the hero component) | Quick links card overlapping the hero by 48 px | `.quick` (search form replaced) |
| 3 | Storm pointer (when active), trust strip | Centered small-caps lines on ivory | — |
| 4 | Services: Buy, Sell, Relocate, Rentals cards | Centered intro, white cards on ivory, four across | `#services` |
| 5 | Broker story (`.story`, broker's portrait) | **Green band**, split: portrait left, eyebrow + h2 + text + gold button right | `#community` (`.dark .split`) |
| 6 | Agents (two or more public) | **White band** (`.section:has(.tile.person)`), portrait cards | `#team` |
| 7 | Communities (`surface-ink`) | Green band, white cards (photo cards or text cards by the existing rule) | — |
| 8 | Guides (three links) | Ivory, rule list | — |
| 9 | Closing band (`home.9.*`) | Green split band, gold button | `#contact` |
| 10 | Footer | `--green-deep` | `footer` |

This gives the alternating evergreen and ivory rhythm with real content only. The reference's "Explore available homes / Live listings will appear here" block has no counterpart and is not built (13.7).

### 13.5 Every public route

No route, URL, title, meta tag or piece of logic changes. "Text hero" / "photo hero" follows the existing rule: a photograph chosen in admin gives the photo hero, otherwise the text hero.

| Route | Existing content (unchanged) | Signature layout |
| --- | --- | --- |
| `/` | see 13.4 | see 13.4 |
| `/buy` | Breadcrumbs; hero + "Search Homes" (when configured); steps (`surface-linen`) + "Request a Showing"; resource links; closing band | Hero; white band with numbered steps; ivory resource rows; green closing band. There is no listing grid (13.7) |
| `/sell` | Hero + valuation button; steps; FAQ + "Talk With Us" | Hero; white band steps; ivory FAQ rows |
| `/rentals` | Hero + "Ask About Rentals"; one section (`surface-linen`) + "Send an Inquiry" | Hero; white band text column |
| `/relocate` | Hero + guide button; resource links (`surface-linen`); closing band | Hero; white band rows; green closing band |
| `/home-valuation`, `/showing`, `/relocation-guide`, `/contact` | Breadcrumbs; hero; `LeadForm`; `ContactPanel` | **Split editorial form page** from 1024 px, by CSS only: `main:has(> .lead-form)` is a two-column grid (`5fr 6fr`, column gap 65 px, inside `--wrap`); breadcrumbs span both columns; a text hero sits top-left, the contact panel below it on the left, the form panel on the right spanning both rows; a photo hero spans both columns above. Below 1024 px: hero, form, contact panel stacked. Fields, validation, tokens, honeypot, messages and the thanks redirect are the existing `LeadForm`, untouched. When the form is not rendered (leads switched off) the page is the plain stacked layout |
| `/thanks/{kind}` | Text hero + two buttons; optional agent line | Text hero; the line in the text column |
| `/our-team` | Intro (h1), agent cards, closing band | Intro left-aligned on ivory; portrait cards (white, `--line` border), three across; green closing band |
| `/our-team/{slug}` | Portrait + name, role, license, bio, verified phone, "Connect With …" (existing `/contact?agent=`); areas section | Split portrait page; areas on the white band |
| `/communities` | Hero; community cards; closing band | Hero; cards (photo or text by the existing rule); green closing band |
| `/communities/{slug}` | Hero + search link (when configured); body; closing band | Hero; text column; green closing band |
| `/guides` | Hero; text cards; closing band | Hero; text cards three across; green closing band |
| `/guides/{slug}` | Article (photo hero or text header, meta, notice, body, sources on `surface-linen`), related links, closing band | Narrow reading column; sources on the white band; rule list; green closing band |
| `/privacy`, `/accessibility` | Hero (headline only) + body | Text hero; body in the `--reading` column, 17 px text, h2 `2rem` |
| `/not-found` and any unmatched URL (404), form error (400) | Text hero + buttons | Text hero |
| `/Error` (500) | Text hero + home button | Text hero. If the theme cannot be resolved the page renders in Classic (4.2) |

### 13.6 Photography: reference placeholders mapped to existing approved assets

Nothing is invented and no new stock is downloaded in this slice. Every image is the one the page already uses in Classic.

| Reference placeholder | Signature uses | Status |
| --- | --- | --- |
| `hero.jpg` | The home page's hero photograph chosen in admin (slot H1; seeded: the porch-front home, or the oaks home) | **Available.** Note: `H1-home-hero-oaks.jpg` is still marked "provisional, pending owner approval" in `PHOTO_CREDITS.md` |
| `buy.jpg` | Buy card photograph (slot S1, porch steps) | Available |
| `sell.jpg` | Sell card photograph (slot S2, kitchen) | Available |
| `rent.jpg` | Rentals card photograph (slot S4, dining room) | Available |
| (no placeholder) | Relocate card (slot S3, cypress) — the site has four service cards, the reference three | Available |
| `community.jpg` | The reference's green split band is filled by the **broker story** with the broker's own portrait (slot K1/P1). Community photographs (slots C0, C1 to C4) | **Gap.** No approved community photograph is recorded. The broker story shows only when the broker is public with an approved portrait; the communities band shows text cards until located photographs are uploaded (existing rule). Owner to supply or approve (section 15) |
| `karly.jpg`, `sarah.jpg` | Each agent's portrait uploaded in admin (slots P1, P3; Angela P2) | **Depends on the owner's uploads.** An agent without an approved, owner-supplied portrait has no card (existing rule); the team band needs two public agents. The implementer checks the production admin (with the owner) and reports which portraits exist |
| Inner page heroes (not in the reference) | Slots I1 to I4, optional | Not uploaded: those pages use the text hero. Optional improvement for the owner |

Crops: the home hero keeps its admin focal point; at 1440 px the 650 px band is a wide crop of a landscape original (2400 px wide sources are sufficient). Portrait cards are 4/5 with the admin focal point.

### 13.7 Deviations from the reference (each deliberate; repeat them in the slice report)

1. **Quick search form → quick links** (T-12): the listing search is a separate service that is not connected; a fake search would mislead.
2. **"Explore available homes" section omitted**: it has no content in this site and its text ("live listings will appear here") is a placeholder.
3. **No listing filters, listing cards, property pages or gallery** (contract "Buy/listings", "Rentals: same listing system"): this application has none by design; Buy and Rentals keep their existing content and links. When the search service goes live the existing `SearchLink` buttons appear by themselves.
4. **Background images → `<img>` elements** with `srcset`, alt text and focal points (no inline styles under the CSP; accessibility; performance).
5. **Google Fonts import removed**; fonts self-hosted (section 12).
6. **Input border darker than the reference** (`--field-border`) to meet 3:1; `--line` stays for decorative rules.
7. **Focus ring is `--gold-light` on dark surfaces** (the reference's `#a47735` is under 3:1 on evergreen).
8. **Hero scrim is flat and darker at phone width** so white text keeps 4.5:1 across the full width.
9. **Header stacks at 900 px rather than 760 px** (the real navigation has more items than fits beside the logo at 768 px).
10. **Four service cards**, not three (Relocate exists); header says "Rent" for `/rentals` as in the reference; "Communities" follows the existing Explore rule.
11. **Cards are not wrapped in a link**; one link per card with a stretched click area (screen-reader name stays short).
12. **Phone, email, address, agent names** come from settings and approved agents; the reference's literals are not copied. No copyright line.
13. **Agent cards link to the profile ("Meet …")**, the existing behavior, rather than "Get in touch".

## 14. Build order

1. **Baseline, from untouched code**: copy the package to `docs/BDR-Signature/`; run all tests; golden HTML fixtures; `site.css` hash; Classic screenshot baseline at 390, 768, 1440 px. Commit point.
2. `Themes/`: definitions, registry, settings, resolver, context; DI; unit tests. (Register Classic only for now.)
3. `App.razor`, `Routes.razor`. Golden tests still pass.
4. `ThemedComponentBase` and the wrapper in `Hero`, `ImageTile`, `ClosingBand`. Golden tests still pass.
5. Hide `site.theme` from the Content screens.
6. Preview: middleware, gate change, endpoints, `ThemePreviewBar`, `preview-bar.css`; tests.
7. Admin: nav link, `Appearance.razor`, `AppearanceUse.razor`, `admin.css` additions; tests.
8. Signature assets: the two logo PNGs (byte copies); Playfair Display (**only after the owner's OK**; otherwise the fallback path).
9. `signature.css` from the reference, then tokens, shell, components, pages in the order of section 13; `SignatureLayout`, `SignatureHeader`, `SignatureFooter`, `SignatureHero`, `SignatureImageTile`, `SignatureClosingBand`; `SiteNavItems.SignatureHeader`.
10. Register `SignatureTheme`. Class-contract, guard, integration and accessibility suites green for both themes at the three widths.
11. Capture the two admin card pictures; Signature evidence screenshots.
12. Re-run the Classic golden and screenshot comparisons. Confirm on a fresh database and on a copy of the current one that visitors still get Classic.
13. Runbook line (section 11). Slice report: changed files, "no migration", test results, missing imagery (13.6), deviations (13.7), font path taken.

Nothing is committed, pushed or deployed unless the owner asks. Signature is published only by the owner pressing "Yes, use this theme".

## 15. For the owner to decide

1. **Playfair Display download.** The headline font in the design is free (Open Font License) but must be downloaded once and stored on our own server (the site may not load fonts from Google). OK to download it? If not, headlines use Georgia, which is already on every computer.
2. **Logo file size.** The two supplied logo files are used exactly as sent. Each is about 150 KB, which is heavy for a small header image. Option: also allow a smaller copy of the same artwork (resized only, not redrawn) for faster loading. Default: use them as sent.
3. **Community photographs.** None are approved yet, so the green "communities" band shows text cards, and the reference's community picture is replaced by the broker story with the broker's portrait. Supply or approve local photographs when available (uploaded under Photos; no code change).
4. **Home photograph.** The oaks photograph is still recorded as "pending owner approval". Confirm which home photograph Signature should lead with (it is the same one Classic uses).
5. **Agent portraits.** The team cards show only agents with an approved portrait. Confirm Karly's, Sarah's and Angela's portraits are uploaded and approved.
6. **Preview opens in a new browser tab**, so the Appearance page stays open behind it. Say so if the same tab is preferred.

## 16. Acceptance

- Fresh and existing databases: the public site is Classic; golden HTML equal; `site.css` and the original logo byte-identical; Classic screenshots within tolerance of the baseline at 390, 768 and 1440 px.
- No migration; the site starts against the current production schema.
- `/admin/appearance` shows two cards with pictures, Classic "In use now". Preview shows the whole public site in Signature on the admin host with the preview bar, while `www` is unchanged, uncached and unindexed for it. "Use this theme" → one sentence → "Yes, use this theme" publishes at once; "Switch back to Classic" restores Classic in one click.
- Unknown or missing stored value: Classic.
- Under Signature every route in 13.5 renders with the Signature header, footer and tokens; never loads `site.css`; under Classic no response references `signature.css` or `bdr-signature`.
- Agents, search links, forms, email, canonical, JSON-LD, sitemap, robots, sign-in and privacy behave identically in both themes (10.3).
- Zero warnings; unit, integration and accessibility tests pass for both themes at 390, 768 and 1440 px; manual pass recorded.
- The slice report lists changed files, missing imagery and the deviations of 13.7.

## S13 amendment to T-3

`site.css` now has three owner-approved marked blocks (quick links S12b, team portraits S12d, community grid S13). Removing all three gives back the S12 file; `ClassicGoldenTests.MarkedBlocks` lists them and the hash is recomputed from the LF bytes on disk.
