# S6 design: lead capture

Written 2026-12-08 by the architect for a Sonnet implementer. Read `ARCHITECTURE.md`, `BROKERAGE_SITE_DESIGN.md` (BD) section 5, the handoff spec section 8, and `V3_IMPLEMENTATION_PLAN.md` section 2.3 (form control styling) first. **Where this file and BD, `BUILD_SLICES.md` or `ARCHITECTURE.md` disagree, this file wins.** S6 is built first of the remaining slices (order: S6, S5, S7, S8, S9, S10).

American English in all UI text, comments and identifiers (center, color, license).

## 1. What S6 delivers

- Four working inquiry forms: `/contact`, `/home-valuation`, `/showing`, `/relocation-guide`. Agent "Connect" links keep going to `/contact?agent={slug}`, which preselects the agent.
- Every valid submission is stored in the database before anything else happens. Mail is sent only when the server has mail settings; with none, leads are simply stored and shown in admin. No lead is lost because mail is missing or failing.
- Spam protection with no third-party script: honeypot, signed timing token, per-address rate limit, antiforgery, server validation, body-size cap.
- Admin: inquiries inbox, detail, status and notes, delete, CSV export, mail status and test message, dashboard counts and warnings.
- **The only migration of the remaining slices** (`AddLeads`), and a **schema gate** so a release that contains it still starts before the owner has imported `schema.sql` (section 3.3).

Not in S6: newsletter (S11, deferred), any file upload, any CAPTCHA, any JavaScript.

## 2. Decisions

| # | Decision | Why |
| --- | --- | --- |
| L-1 | **Schema gate.** `AddLeads` is an *optional* migration at startup: when it is the only pending migration the app starts, lead capture is off (pages look exactly as they do today: intro plus contact panel), and it switches on by itself within 30 seconds of the import. Any other pending migration still stops the start | The agents cannot import schema on the host. Without the gate, publishing this release before the import takes the live site down |
| L-2 | One migration, two tables: `Leads`, `OutboxEmails`. No other remaining slice adds schema | Owner constraint: as few imports as possible |
| L-3 | **Four forms, not five.** There is no separate inline form on agent profiles. "Connect With {name}" stays a link to `/contact?agent={slug}`; a contact lead with an agent selected is routed to that agent and its thank-you line names her. `LeadKind` has no `Agent` or `Newsletter` value | Owner fact: Connect links go to `/contact?agent={slug}`. One form fewer to build, test and keep accessible. Deviation from spec section 6 (profile section 3), recorded |
| L-4 | No IP address and no IP hash is stored. The rate limiter keeps addresses in memory only | Data minimization; BD's `IpHash` is dropped |
| L-5 | The outbox row holds no subject or body. Mail text is composed from the `Lead` row at send time | No second copy of personal data; deleting a lead removes its pending mail (cascade) |
| L-6 | Mail not configured at the moment a lead is saved: **no outbox row is created**. Leads received while mail was off are never mailed automatically later; admin has a "Send notification" button per lead | No burst of stale mail (or late acknowledgements to visitors) when the owner finally fills the settings |
| L-7 | Suspected spam is never discarded: it is stored with `Status = Spam`, gets the normal thank-you page, sends nothing, and can be rescued in admin ("Not spam"). Spam older than 30 days is deleted by the worker | A false positive (for example a password manager filling the honeypot) must not lose a real lead |
| L-8 | Rate limit: **10 posts per client address per 10 minutes** across the four form paths (BD said 5). Validation re-renders count, and offices share addresses | 5 was too tight for an honest visitor correcting errors. Honeypot and timing are the main spam filters; the limiter bounds floods |
| L-9 | Package: **MailKit** (already named in `ARCHITECTURE.md` section 2). If it cannot be restored, use `System.Net.Mail.SmtpClient` behind the same `IEmailSender` (STARTTLS on 587 only) and say so in the slice report; do not stop | Keeps the build autonomous |
| L-10 | Acknowledgement mail to the visitor stays **off** (`SendAcknowledgements` false). The switch is added to the settings form; one shared text (`ack.subject`, `ack.body`) | Owner has not approved visitor-facing mail; the mailbox may not exist yet |
| L-11 | The draft privacy text is replaced (update set `content-7`) with a plain description of what this slice actually does. It remains a **draft**: gate G3 (`PrivacyVersion`) stays open until the owner approves it | The form links to the policy; the policy must not be one sentence that omits storage and email |
| L-12 | A failed antiforgery check (HTTP 400) on a public page shows a friendly "form could not be processed" page, not the "page not found" copy | Today a 400 re-executes `/not-found` |

## 3. Data

### 3.1 Entities (`Data/Entities.cs`)

Both extend `Entity` (`Id`, `CreatedUtc`, `UpdatedUtc`). Enums are stored as strings (`HasConversion<string>()`), so the table is readable in the hosting panel.

```csharp
public enum LeadKind { Contact, Valuation, Showing, RelocationGuide }
public enum LeadStatus { New, Contacted, Closed, Spam }
public enum LeadInterest { None, Buy, Sell, Relocate, Rentals, Other }
public enum PreferredContact { None, Email, Call, Text }
public enum OutboxPurpose { Notify, Agent, Ack }
```

**`Lead`** (table `Leads`)

| Property | Type / max | Notes |
| --- | --- | --- |
| `SubmissionId` | `Guid`, unique index | From the form token; a repeated post of the same rendered form never creates a second row |
| `Kind` | string 20 | |
| `Status` | string 20 | Default `New` |
| `SpamReason` | string 20 | `""`, `honeypot`, `fast`, `token` |
| `AgentId` | `int?`, FK `Agents`, `OnDelete(SetNull)` | Only a public agent can be chosen |
| `Interest` | string 20 | `None` when the form has no interest field |
| `Name` | 200 | |
| `Email` | 200 | |
| `Phone` | 50 | |
| `PreferredContact` | string 10 | |
| `Message` | `nvarchar(max)` | Validation caps it at 4,000 characters |
| `Extra` | `nvarchar(max)` | JSON object of the kind-specific fields, keyed by field id (section 4.2), values as typed. Written with `System.Text.Json`; never contains a field that was left blank |
| `SourcePath` | 200 | Path of the form page, no query |
| `ReferrerHost` | 200 | Host only; blank when internal or absent |
| `UtmSource`, `UtmMedium`, `UtmCampaign` | 100 each | |
| `ConsentText` | 1000 | The consent line as shown (plain text of block `form.consent`) |
| `PrivacyVersion` | 50 | `SiteSettings.PrivacyVersion` at the time |
| `Notes` | `nvarchar(max)` | Admin only |

Indexes: unique `SubmissionId`; `(Status, CreatedUtc)`. There is deliberately no IP column, no score, no marketing-consent column.

**`OutboxEmail`** (table `OutboxEmails`)

| Property | Type / max | Notes |
| --- | --- | --- |
| `LeadId` | `int`, FK `Leads`, `OnDelete(Cascade)` | |
| `Purpose` | string 20 | `Notify` (brokerage), `Agent` (routed agent), `Ack` (visitor) |
| `To` | 1000 | Comma-separated addresses, resolved when the row is created |
| `Attempts` | int | |
| `NextAttemptUtc` | `DateTime` | Index. Also used as the lease (section 6.3) |
| `SentUtc` | `DateTime?` | |
| `FailedUtc` | `DateTime?` | Set when attempts are exhausted |
| `LastError` | 500 | Exception type and the first 300 characters of its message; never a password |

`SiteDbContext`: `DbSet<Lead> Leads`, `DbSet<OutboxEmail> OutboxEmails`, the indexes and relationships above.

### 3.2 Migration

**One migration: `AddLeads`.** `dotnet ef migrations add AddLeads`. It must contain only `CREATE TABLE Leads`, `CREATE TABLE OutboxEmails`, their indexes and foreign keys. Read the generated file: no `ALTER` of an existing table, no data. Then `pwsh scripts\make-schema.ps1` to regenerate `.local/schema.sql` (git-ignored; idempotent).

No later slice (S5, S7, S8, S9, S10) adds a migration. If an implementer of a later slice believes one is needed, that is a stop-and-ask.

### 3.3 Schema gate (L-1)

New `Common/LeadSchema.cs`:

```csharp
/// Lead capture needs the AddLeads migration. Until the owner imports schema.sql the tables do not exist;
/// everything that touches Leads or OutboxEmails asks this first.
public sealed class LeadSchema(IDbContextFactory<SiteDbContext> factory, TimeProvider time)
{
    public const string MigrationSuffix = "_AddLeads";
    public static readonly TimeSpan RecheckEvery = TimeSpan.FromSeconds(30);
    public ValueTask<bool> IsReadyAsync(CancellationToken ct = default);
}
```

- `IsReadyAsync`: once it has answered true it answers true for the life of the process with no query. While false, it re-checks at most every 30 seconds: `ready = !(await db.Database.GetPendingMigrationsAsync()).Any(m => m.EndsWith(MigrationSuffix))`. A database error answers false (and is retried after the interval). Guard concurrent checks with a `SemaphoreSlim`.
- Registered as a singleton. `TimeProvider.System` is registered as a singleton in `Program.cs` (first use of `TimeProvider`; ARCHITECTURE section 3 "Time").
- `StartupChecks.DatabaseAsync`: split the pending list. `public static readonly string[] OptionalMigrationSuffixes = [LeadSchema.MigrationSuffix];`. Pending migrations that end with an optional suffix do **not** fail the start; they produce one `LogWarning`: "Lead capture is off: migration AddLeads has not been imported. Import schema.sql (scripts/make-schema.ps1) in the hosting panel; forms switch on by themselves afterwards." Any other pending migration fails exactly as today, and the failure message lists every pending migration including the optional one.
- `/internal/diag` gains a line `lead capture: on|off (AddLeads pending)`.
- Readers of the gate: `LeadForm` (renders nothing when off), the POST handler (never reached when the form is not rendered), `OutboxWorker` (skips its cycle), `/internal/run/outbox` (answers `lead capture is off`), every admin leads page and the dashboard panel (show the notice in section 7.6 instead of querying).
- Development always migrates fully, so the gate is always on there.

The seeder never touches the two tables, so seeding is unaffected.

## 4. Public forms

### 4.1 Pages

| Route | Page file | `LeadKind` | Form heading block |
| --- | --- | --- | --- |
| `/contact` | `Pages/Contact.razor` | `Contact` | `contact.form.headline` |
| `/home-valuation` | `Pages/HomeValuation.razor` | `Valuation` | `home-valuation.form.headline` |
| `/showing` | `Pages/Showing.razor` | `Showing` | `showing.form.headline` |
| `/relocation-guide` | `Pages/RelocationGuide.razor` | `RelocationGuide` | `relocation-guide.form.headline` |

Each page keeps its `Breadcrumbs`, its text `Hero` (variant 3) and its `ContactPanel`, and gains one line between them: `<LeadForm Kind="LeadKind.Contact" />`. Remove the "arrives with S6" comments.

Query parameters read on GET (`[SupplyParameterFromQuery]` on the page, passed to the form):

- `/contact?interest=buy|sell|relocate|rentals` preselects the interest. Anything else is ignored.
- `/contact?agent={slug}` and `/showing?agent={slug}` preselect the agent when `Snap.PublicAgent(slug)` is not null. An unknown or non-public slug is ignored on GET (no error, no name shown).
- `utm_source`, `utm_medium`, `utm_campaign` are copied into hidden fields (trimmed, at most 100 characters, characters outside `[A-Za-z0-9 _.\-]` removed).

`AgentProfile.razor` is unchanged: the button still links to `/contact?agent={slug}`. `Rentals.razor`: the two CTAs "Ask About Rentals" and "Send an Inquiry" link to `/contact?interest=rentals` (spec section 6); add them if they are not there.

### 4.2 Field definitions (`Common/LeadForms.cs`)

One static registry describes every form; the component renders from it, the validator validates from it, the admin detail and the CSV label from it. No form has its own Razor markup.

```csharp
public enum LeadFieldType { Text, Email, Tel, TextArea, Select, Radio }
public sealed record LeadField(string Id, string Label, LeadFieldType Type, bool Required = false, int MaxLength = 200,
    string? Autocomplete = null, string? InputMode = null, string? Hint = null, IReadOnlyList<(string Value, string Label)>? Options = null, bool Core = false);
public sealed record LeadFormSpec(LeadKind Kind, string Slug, string Path, string FormName, IReadOnlyList<LeadField> Fields, string SubmitLabel);
public static class LeadForms { public static LeadFormSpec For(LeadKind kind); public static LeadFormSpec? ForPath(string path); public static LeadFormSpec? ForSlug(string slug); }
```

`Core` fields map to `Lead` columns (`Name`, `Email`, `Phone`, `PreferredContact`, `Interest`, `Agent`, `Message`); every other field goes into `Extra` under its id. `Slug` is the thank-you slug (`contact`, `valuation`, `showing`, `relocation-guide`). `FormName` is `lead-{slug}`. The form field `name` attribute and the element `id` are both the field id.

Common fields (same definition wherever used):

| Id | Label | Type | Max | `autocomplete` | Other |
| --- | --- | --- | --- | --- | --- |
| `Name` | Name | Text | 200 | `name` | |
| `Email` | Email address | Email | 200 | `email` | `inputmode="email"`, `spellcheck="false"` |
| `Phone` | Phone number | Tel | 50 | `tel` | `inputmode="tel"` |
| `PreferredContact` | How should we reach you? | Radio | | | Options: `Email` "Email", `Call` "Phone call", `Text` "Text message". No default selection |
| `Agent` | Is there someone you would like to work with? | Select | | | First option `""` "No preference", then each public agent (value = slug, label = name) in sort order. **The field is not rendered when no agent is public** |

Forms (order is render order; "req" = required):

**Contact** (`Send message`)

1. `Name` req
2. `Email`
3. `Phone`
4. `PreferredContact`
5. `Interest` — "What can we help with?", Select, req. Options: `""` "Choose one", `Buy` "Buying a home", `Sell` "Selling a home", `Relocate` "Relocating to the area", `Rentals` "Vacation or short-term rental", `Other` "Something else". Preselected from `?interest=`.
6. `Agent`
7. `Message` — "Message", TextArea, req, max 4000, 6 rows

**Valuation** (`Request valuation`)

1. `Name` req, 2. `Email`, 3. `Phone`, 4. `PreferredContact`
5. `PropertyAddress` — "Property address", Text, req, max 300, `autocomplete="street-address"`
6. `Beds` — "Bedrooms", Select: `""` "Choose one", `1`, `2`, `3`, `4`, `5+` "5 or more"
7. `Baths` — "Bathrooms", Select: `""` "Choose one", `1`, `1.5`, `2`, `2.5`, `3`, `3.5`, `4+` "4 or more"
8. `Condition` — "Condition", Select: `""` "Choose one", "Move-in ready", "Needs some updates", "Needs major repairs", "Not sure" (value = label)
9. `Timeline` — "When are you thinking of selling?", Select: `""` "Choose one", "As soon as possible", "Within 3 months", "3 to 6 months", "6 to 12 months", "Just curious for now"
10. `Message` — label "Anything else we should know?", TextArea, max 4000

**Showing** (`Request showing`)

1. `Name` req, 2. `Email`, 3. `Phone`, 4. `PreferredContact`
5. `PropertyAddress` — "Property address or listing number", Text, req, max 300, `autocomplete="off"`
6. `PreferredTime` — "Preferred day and time", Text, req, max 200, hint "For example: Saturday morning, or any weekday after 5."
7. `AlternateTime` — "Another time that works", Text, max 200
8. `Agent`
9. `Message` — label "Notes", TextArea, max 4000

**RelocationGuide** (`Request the guide`)

1. `Name` req
2. `Email` req
3. `Phone`
4. `CurrentCity` — "Where are you moving from?", Text, max 200, `autocomplete="address-level2"`
5. `MoveTimeframe` — "When do you plan to move?", Select: `""` "Choose one", "Within 3 months", "3 to 6 months", "6 to 12 months", "More than a year", "Not sure yet"
6. `TargetArea` — "Areas you are considering", Text, max 200
7. `Message` — label "Questions for us", TextArea, max 4000

Cross-field rules (`LeadValidator.Validate(spec, values, snapshot)` returns field id → message, in field order):

| Rule | Message (on the field named) |
| --- | --- |
| A required field is blank | "Enter your name." / "Enter the property address." / "Choose what we can help with." / "Enter a message." / "Enter your preferred day and time." / "Enter your email address." (per field; write one per required field, sentence case, ending with a period) |
| Over max length | "{Label} must be {max} characters or fewer." |
| `Email` filled and not `SettingsValidator.IsEmail` | "Enter an email address in the format name@example.com." |
| `Phone` filled and has fewer than 7 digits, or a character outside digits, space, `+ - ( ) .` and `x` | "Enter a phone number, such as 985 555 0100." (the example must not be a real number: use the reserved 555-01xx range) |
| Forms other than RelocationGuide: `Email` and `Phone` both blank | On `Email`: "Enter an email address or a phone number so we can reply." |
| `PreferredContact` is `Call` or `Text` and `Phone` blank | On `Phone`: "Enter a phone number so we can call or text you." |
| `PreferredContact` is `Email` and `Email` blank | On `Email`: "Enter an email address so we can email you." |
| A Select or Radio value not among its options | "Choose one of the listed options." |
| `Agent` filled and not a public agent's slug | "Choose a team member from the list." |

Values are trimmed; line breaks in single-line fields are removed; text areas are normalized with `AdminPageBase.NormalizeText`. Nothing typed by a visitor is ever rendered through `SafeText` or as markup: Razor encodes it, mail is plain text.

The guard test that forbids phone-shaped literals in public Razor files must still pass: the example number lives in `LeadForms.cs`/`LeadValidator.cs` (code, not Razor), in the 555-01xx range, and the guard's pattern list is extended to allow exactly that string there if it scans `Common/`.

### 4.3 `Components/Shared/LeadForm.razor`

Static SSR, one component for all four kinds. Reads posted values from `HttpContext.Request.Form` the way `AdminPageBase` does (cascading `HttpContext`); no `EditForm`, no `[SupplyParameterFromForm]` model.

Markup (classes exist in `site.css` unless marked new):

```html
<section class="section lead-form" id="lead-form" aria-labelledby="lead-form-heading">        <!-- lead-form: new -->
  <div class="container"><div class="reading">
    <h2 id="lead-form-heading">{block {page}.form.headline}</h2>
    <!-- error summary (only on a failed post) -->
    <div class="error-summary" role="alert" tabindex="-1">                                   <!-- new, tokens only -->
      <h3>There is a problem</h3>
      <ul><li><a href="/contact#Email">Enter an email address or a phone number so we can reply.</a></li>…</ul>
    </div>
    <p class="form-note">{block form.required.note}</p>
    <form method="post" action="{path}#lead-form" @formname="lead-contact" @onsubmit="SubmitAsync" novalidate>
      <AntiforgeryToken />
      <input type="hidden" name="t" value="{token}" />
      <input type="hidden" name="utm_source" …/> <input type="hidden" name="utm_medium" …/> <input type="hidden" name="utm_campaign" …/> <input type="hidden" name="ref" …/>
      <div class="hp" aria-hidden="true">                                                    <!-- new -->
        <label for="reference_code">Leave this field empty</label>
        <input id="reference_code" name="reference_code" type="text" tabindex="-1" autocomplete="off" />
      </div>
      … one .field per LeadField …
      <button class="button" type="submit">Send message</button>
      <div class="form-consent"><RichText Text="{block form.consent}" /></div>
    </form>
  </div></div>
</section>
```

- `action="{path}#lead-form"`: after a post that re-renders (errors), the browser scrolls to the form and the error summary, with no script. Links in the summary use the full path plus fragment (`/contact#Email`) because `<base href="/">` would otherwise send a bare `#Email` to the home page.
- A field: `<div class="field">`, `<label for>` with ` <span class="field__required">(required)</span>` when required, optional hint `<p class="field__hint" id="{Id}-hint">`, on error `<p class="validation-message" id="{Id}-error"><span class="visually-hidden">Error: </span>…</p>` placed between label and control, control with `aria-invalid="true"` when in error and `aria-describedby` listing the hint and error ids that exist, `required` attribute **not** used (`novalidate`; the server is the validator and its messages are the accessible ones), `maxlength` set.
- Radio group: `<fieldset class="field"><legend>…</legend>` with one `<label class="choice"><input type="radio" name="PreferredContact" value="Email"> Email</label>` per option; the error message sits after the legend and the fieldset carries `aria-describedby`.
- Select: the option matching the current value has `selected`.
- Every posted value is echoed back on a re-render (text, selections, radios, text areas). Hidden `utm_*` and `ref` are echoed too.
- `ref`: on GET, the host of the `Referer` header when it is an absolute http(s) URL whose host differs from the request host and from the canonical host; otherwise blank. Validated on POST as a host name (letters, digits, dots, hyphens; at most 200), else dropped.
- On a failed post the component also renders `<PageTitle>Error: {page title}</PageTitle>` after `PageHead`'s (the later title wins), so a screen reader hears the error state when the page loads.
- A page-level message (`form.error.save` or `form.error.expired`) is shown in the same `error-summary` box, as a paragraph, with no list.
- When `LeadSchema.IsReadyAsync()` is false the component renders nothing at all.

New CSS (in `site.css`, tokens only, no new color): `.lead-form` spacing; `.error-summary` (2 px `var(--error)` border, padding, links underlined, `:focus` ring); `.form-note`, `.form-consent` (`font-size:.875rem`); `.choice` (inline-flex, 44 px min height, gap); `fieldset.field` (no border, no padding, `legend` styled like `label`); `.hp { position:absolute; left:-10000px; top:auto; width:1px; height:1px; overflow:hidden; }`. The honeypot is hidden with this class, not with `display:none` and not with an inline style. Print: `.lead-form { display:none }`.

### 4.4 Thank-you page (`Pages/Thanks.razor`)

- Route `@page "/thanks/{Kind}"`. `Kind` must be a `LeadFormSpec.Slug`; anything else is `Navigation.NotFound()`.
- `<PageHead Title="{thanks.headline} | {DisplayName}" NoIndex="true" />`, text `Hero` with `thanks.headline` as `h1` and `thanks.{kind}.body` as body.
- `/thanks/contact?agent={slug}` and `/thanks/showing?agent={slug}`: when the slug is a public agent, a second paragraph from `thanks.agent.body` with `{agent}` replaced by her name (plain text replacement, rendered encoded). An unknown slug adds nothing. The agent slug is the only query value; it is not visitor data.
- Actions: `<Cta Href="/">Return to the home page</Cta>` and, when live, `<Cta Href="/guides" Secondary="true">Read Our Guides</Cta>` (hidden until S7 publishes a guide).
- The page is reachable directly; that is fine (it claims nothing personal). `robots.txt` already disallows `/thanks/`.
- Not in the sitemap (S10), not a `SitePage`, not in `LiveRoutes`.

### 4.5 Friendly 400 (L-12)

`NotFound.razor` reads `HttpContext.Response.StatusCode`. When it is 400 it shows `formerror.headline` / `formerror.body` and a "Go back to the home page" button instead of the not-found copy (title `{formerror.headline} | {DisplayName}`, still `NoIndex`). 404 behavior is unchanged.

## 5. Post handling

### 5.1 Form token (`Common/LeadFormToken.cs`)

`IDataProtectionProvider.CreateProtector("BeautifulDay.LeadForm.v1")`. Payload `"{slug}|{renderedUtcTicks}|{submissionId:N}"`, protected, base64url. `Create(slug, now)` and `TryRead(token, out slug, out rendered, out submissionId)`. Data-protection keys already persist (`DataProtection:KeyPath`), so a token survives an app restart and a redeploy.

On a re-render after validation errors the same token is written back (same `SubmissionId`, same render time). After `form.error.expired` or an unreadable token a fresh one is issued.

### 5.2 `LeadGuard` (`Common/LeadGuard.cs`, pure, unit-tested)

```csharp
public enum GuardVerdict { Accept, Spam, Expired }
public static (GuardVerdict Verdict, string Reason) Check(bool tokenValid, string tokenSlug, string formSlug, DateTime renderedUtc, DateTime nowUtc, string honeypot);
```

| Condition (first match wins) | Verdict | Reason |
| --- | --- | --- |
| Token missing, unreadable, or for another form | Spam | `token` |
| Honeypot not empty (after trim) | Spam | `honeypot` |
| `now - rendered` under 3 seconds (or negative) | Spam | `fast` |
| `now - rendered` over 2 hours | Expired | |
| otherwise | Accept | |

### 5.3 `SubmitAsync` order

1. (Middleware, before the component) body-size cap, rate limiter, antiforgery. See 5.4.
2. Read values. `LeadGuard.Check`.
3. **Spam:** build a `Lead` from the posted values with every value truncated to its column length, `Status = Spam`, `SpamReason` set, a new `SubmissionId` when the token gave none; save (ignore a failure); create no outbox row; redirect to the thank-you page exactly as a real lead would. The response must be indistinguishable from success.
4. **Expired:** re-render with `form.error.expired`, a fresh token, values kept. Nothing is stored.
5. Validate (4.2). Errors: re-render with summary, inline messages, values kept. Nothing is stored.
6. If a lead with this `SubmissionId` already exists: redirect to the thank-you page (double click, back-and-resubmit).
7. Build the `Lead` (`Status = New`, `SourcePath = spec.Path`, `ConsentText` = plain text of `form.consent` with link marks removed, `PrivacyVersion` from settings, `AgentId` from the validated slug) and the outbox rows (section 6.2); **one `SaveChangesAsync`** (one transaction).
   - A unique-index violation on `SubmissionId` (SQL 2601/2627) is treated as step 6.
   - Any other failure: log an error (kind and exception type only; no field values), re-render with `form.error.save` and the values kept. Never redirect to the thank-you page.
8. Signal the outbox worker (section 6.3), then `Nav.NavigateTo("/thanks/{slug}")`, with `?agent={slug}` appended when an agent was chosen. No other value ever goes into a URL.

Logging: one `Information` line per stored lead with its id, kind and status. Never a name, address, phone or message.

### 5.4 Middleware (`Program.cs`)

- `builder.Services.AddRateLimiter(...)` with a **global** partitioned limiter: when the method is POST and `LeadForms.ForPath(path)` is not null, a fixed window of 10 permits per 10 minutes keyed by `ClientAddress.Resolve(context, trusted)?.ToString() ?? "unknown"`, `QueueLimit = 0`; every other request gets `RateLimitPartition.GetNoLimiter`. `OnRejected`: status 429, `Retry-After: 600`, `Cache-Control: no-store`, and a short `text/plain; charset=utf-8` body: "Too many requests. Please wait a few minutes and try again." (a body is written so the status-code re-execution does not replace it). The limiter options (`PermitLimit`, `Window`) are read from `LeadCapture:RateLimit:Permits` (default 10) and `LeadCapture:RateLimit:WindowMinutes` (default 10) so tests can lower them.
- `app.UseRateLimiter()` after `UseAdminPathRules`, before `UseAuthentication`.
- Body-size cap: a small inline middleware before the rate limiter; for a POST to a lead form path, set `IHttpMaxRequestBodySizeFeature.MaxRequestBodySize = 64 * 1024` when the feature is present and not read-only. Admin uploads are unaffected.
- `builder.Services.AddSingleton(TimeProvider.System)`, `AddSingleton<LeadSchema>()`, `AddSingleton<MailSettings>()`, `AddSingleton<IEmailSender, SmtpEmailSender>()`, `AddSingleton<OutboxDrainer>()`, `AddHostedService<OutboxWorker>()`; `app.MapOutboxJob()`; `app.MapLeadExport()`.

## 6. Mail

### 6.1 Settings (`Common/Email/MailSettings.cs`)

Read from configuration on every use (the server's `appsettings.Local.json` is loaded with `reloadOnChange`, so filling it in needs no redeploy; an app restart is not required either).

| Key | Meaning | Default |
| --- | --- | --- |
| `Email:Host` | SMTP relay host | none |
| `Email:Port` | | 587 |
| `Email:Security` | `StartTls`, `SslOnConnect` or `Auto` | `SslOnConnect` when the port is 465, otherwise `StartTls` |
| `Email:User`, `Email:Password` | Credentials; authentication is skipped when `User` is blank | none |
| `Email:From` | Sender address | none |
| `Email:FromName` | Sender display name | `SiteSettings.DisplayName` |

`IsConfigured` is true only when `Host` and `From` are non-blank, `From` passes `SettingsValidator.IsEmail`, and **neither value contains `REPLACE`** (the runbook's template uses `REPLACE` placeholders; a half-filled file must count as "not configured"). `LaunchChecklist` gate G4 uses `MailSettings.IsConfigured` instead of its own `Email:Host` test. Mail settings are never a startup check: the app starts without them.

Development convenience: `Email:Host = "log"` (Development only) selects a sender that logs "would send {purpose} to {count} recipient(s)" and succeeds; in any other environment the value `log` counts as not configured.

Never log, display or export `Email:User` or `Email:Password`. Admin shows only "Mail server: {Host}:{Port}" and the From address.

### 6.2 What is queued (in the same save as the lead)

Only when the lead is `New` and `MailSettings.IsConfigured`:

| Row | Condition | `To` |
| --- | --- | --- |
| `Notify` | `SettingsValidator.NotifyAddresses(LeadNotifyEmails)` has at least one valid address | Those addresses, comma-joined |
| `Agent` | The lead has an agent whose `Email` passes `IsEmail` and is not already among the `Notify` addresses (case-insensitive) | The agent's address |
| `Ack` | `SendAcknowledgements` is on, the lead has a valid `Email`, and blocks `ack.subject` and `ack.body` are filled | The visitor's address |

`NextAttemptUtc = now`. With mail not configured, or no recipient, no row is created and the lead simply waits in admin (L-6).

### 6.3 Sending (`Common/Email/`)

- `IEmailSender.SendAsync(EmailMessage message, CancellationToken ct)`; `EmailMessage(IReadOnlyList<string> To, string Subject, string TextBody, string? ReplyTo)`. `SmtpEmailSender` uses MailKit: connect (20 s timeout), authenticate when a user is set, send a `text/plain; charset=utf-8` message, disconnect. One connection per message is fine at this volume.
- `LeadMail.Compose(OutboxPurpose purpose, Lead lead, Agent? agent, SiteSnapshot snap, IConfiguration config, TimeZoneInfo zone)` returns the `EmailMessage` (pure, unit-tested):
  - **Notify / Agent.** Subject: `New website inquiry: {kind label} from {name}` (name with control characters removed, at most 80 characters). `ReplyTo`: the lead's email when valid. Body, plain text, one field per line, blank fields omitted: an opening line "A new inquiry arrived through the website."; `Type`, `Received` (America/Chicago, for example "December 8, 2026 3:42 PM Central"), `Name`, `Email`, `Phone`, `Preferred contact`, `Interested in`, `Team member requested`, each `Extra` field as "{field label}: {value}" in form order, a blank line, `Message:` and the message, a blank line, `Sent from: {SourcePath}`, and `Open in admin: https://{first Admin:Hosts entry}/admin/leads/{id}` (omitted when there is no admin host or the host is `localhost`).
  - **Ack.** Subject: block `ack.subject`. Body: block `ack.body` with `{firstName}` (first word of the name) and `{brokerage}` (`DisplayName`) replaced. It never contains the visitor's message or any other submitted value. No `ReplyTo`.
- `OutboxDrainer.DrainAsync(int max = 10, CancellationToken ct)` returns `(sent, failed, remaining)`:
  1. Return at once when `LeadSchema` is not ready or mail is not configured.
  2. Read up to `max` rows with `SentUtc == null && FailedUtc == null && NextAttemptUtc <= now`, oldest first.
  3. For each: **lease** it with `ExecuteUpdateAsync` (`NextAttemptUtc = now + 10 minutes`, `Attempts = Attempts + 1`) filtered on `Id` and the `NextAttemptUtc` value just read; skip the row when 0 rows were updated (another instance has it). Load the lead (and agent), compose, send. Success: `SentUtc = now`, `LastError = ""`. Failure: `LastError` set; `NextAttemptUtc = now + backoff(Attempts)` with backoff 1 min, 5 min, 15 min, 1 h, 3 h, 6 h, 12 h, 24 h; after the 8th failed attempt `FailedUtc = now`.
  4. A lead is never created, changed or duplicated by the drainer.
- `OutboxWorker : BackgroundService`: waits on a `SemaphoreSlim` signal or 60 seconds, whichever comes first, then calls `DrainAsync` in a loop until nothing is due. `OutboxDrainer.Signal()` releases the semaphore; `SubmitAsync` calls it after a successful save, so mail leaves within a second or two and does not wait for the timer. Every exception in a cycle is caught and logged (type only); the worker never dies. Once a day (first cycle after 24 h since the last) it deletes `Spam` leads older than 30 days and sent outbox rows older than 90 days.
- `POST /internal/run/outbox` (`MapOutboxJob`): same `X-Internal-Token` check as `/internal/diag` (404 when wrong or when the token is shorter than 32 characters); runs `DrainAsync(50)`; answers `text/plain` "sent: n, failed: n, remaining: n" or "lead capture is off" / "mail is not configured"; `Cache-Control: no-store`.

## 7. Admin

All pages: `@layout AdminLayout`, `[Authorize(Roles = AdminDefaults.Role)]`, inherit `AdminPageBase`, plain forms with antiforgery, Post/Redirect/Get. `AdminLayout.Links` gains `("/admin/leads", "Inquiries")` directly after Dashboard. Times are shown in America/Chicago (`TimeZoneInfo.FindSystemTimeZoneById("America/Chicago")` through a small `SiteTime` helper that takes `TimeProvider`).

### 7.1 `/admin/leads` (`LeadIndex.razor`)

- Filters by GET query: `status` (`open` = New + Contacted, default; `New`; `Contacted`; `Closed`; `Spam`; `all`) and `kind`. A plain `<form method="get">` with two selects and a "Filter" button.
- Table, newest first, 50 per page (`?page=`): Received, Type, Name (link to detail), Contact (email and phone as text), Team member, Status. A `<caption>` states the filter and the count. Previous / Next links.
- Above the table: mail status line (7.5) and a link "Download these inquiries (CSV)" carrying the same filter.
- Empty state: "No inquiries match this filter."

### 7.2 `/admin/leads/{id}` (`LeadDetail.razor`)

- Definition list of every stored field with its form label; `Extra` fields labeled from `LeadForms`; the message in a `<p class="preserve">` (`white-space: pre-wrap`, encoded text). Email and phone are `mailto:` / `tel:` links.
- Form "Status and notes": status select (New, Contacted, Closed, Spam), notes text area (max 4000), Save.
- A lead in `Spam`: the reason in words ("The hidden anti-spam field was filled", "Sent less than 3 seconds after the page loaded", "The form's security token was missing or invalid") and a button **Not spam** (sets `New`).
- Section "Email": each outbox row (purpose, recipients, attempts, sent time or next attempt, last error). Button **Send notification** (own small form): queues a fresh `Notify` row (and `Agent` row under the 6.2 conditions) when mail is configured and there is a recipient; otherwise it is disabled with the reason beside it. It never queues an `Ack`.
- Link "Delete this inquiry" to 7.3.

### 7.3 `/admin/leads/{id}/delete` (`LeadDelete.razor`)

Confirmation page stating the name and received time and that deletion is permanent; "Delete permanently" posts and deletes the lead (its outbox rows cascade), then redirects to the list with a saved notice. This is how a visitor's deletion request is honored.

### 7.4 `GET /admin/leads/export.csv` (`MapLeadExport`, minimal API)

- `.RequireAuthorization(p => p.RequireRole(AdminDefaults.Role))`; the path is under `/admin`, so the admin-host rule and `no-store` already apply. Same `status` and `kind` filters as the list; no paging; hard cap 5,000 rows.
- `text/csv; charset=utf-8` with a BOM (Excel), `Content-Disposition: attachment; filename="inquiries-{yyyyMMdd}.csv"`.
- Columns: Id, Received (Central), Type, Status, Name, Email, Phone, Preferred contact, Interested in, Team member, Message, Details (the `Extra` fields as "Label: value; Label: value"), Source page, Referrer, UTM source, UTM medium, UTM campaign, Notes.
- RFC 4180 quoting. **Formula-injection guard:** a cell whose first character is `=`, `+`, `-`, `@`, tab or carriage return is prefixed with a single quote. `Common/Csv.cs`, unit-tested.

### 7.5 `/admin/leads/mail` (`LeadMailStatus.razor`)

- "Mail server": configured or not; when configured the host, port and From address. When not: "Email is not set up on the server. New inquiries are saved and shown here, but no notification is sent. Add the Email settings to appsettings.Local.json on the server (deployment runbook)."
- "Notification addresses": the `LeadNotifyEmails` value with a link to Site settings; a warning when blank.
- Counts: waiting, failed. The last 20 outbox rows with errors.
- Form "Send a test message": one address field (prefilled with the first notification address); sends synchronously through `IEmailSender` (subject "Test message from the Beautiful Day Realty website", one-line body); shows "Sent." or the error type and message. No outbox row, nothing stored. Disabled when mail is not configured.

### 7.6 Dashboard and settings

- `Dashboard.razor`, new panel "Inquiries" above "Team": "{n} new" with a link; then warnings, each only when true: mail not configured (text of 7.5); `LeadNotifyEmails` blank ("No notification address is set. Inquiries are saved here but nobody is emailed."); "{n} notification(s) could not be sent" linking to 7.5. When the schema gate is off the panel shows only: "Inquiry forms are switched off until the database update is imported (schema.sql, migration AddLeads). The rest of the site is unaffected." and every `/admin/leads*` page shows the same notice and runs no query.
- `SettingsEdit.razor`, fieldset "Inquiries and privacy": add `<CheckField Id="SendAcknowledgements" Label="Email visitors a confirmation that their request was received" Hint="Off by default. Needs mail to be set up on the server." />` and persist it. No validator change.

## 8. Content keys and update set

New keys in `Data/Seed/content.json` (inserted when missing):

| Key | Text |
| --- | --- |
| `contact.form.headline` | Send us a message |
| `home-valuation.form.headline` | Tell us about your property |
| `showing.form.headline` | Request a showing |
| `relocation-guide.form.headline` | Request the relocation guide |
| `form.required.note` | Fields marked (required) must be filled in. |
| `form.consent` | We use the information you send to respond to your request. Read our [Privacy Policy](/privacy). |
| `form.error.save` | We could not send your request. Please try again in a moment. What you typed is still in the form. |
| `form.error.expired` | This form was open for a long time. Please check your details and send it again. |
| `thanks.headline` | Request received |
| `thanks.contact.body` | Thank you. Your inquiry has been received. |
| `thanks.valuation.body` | Thank you. We have received your valuation request. |
| `thanks.showing.body` | Your showing request has been received. An agent will contact you to confirm availability. |
| `thanks.relocation-guide.body` | Thank you. Your relocation guide request has been received. |
| `thanks.agent.body` | Your inquiry has been received for {agent}. |
| `formerror.headline` | We could not process that form |
| `formerror.body` | The page may have been open too long, or your browser did not send the security token the form needs. Go back, reload the page and try again. |
| `ack.subject` | We received your request |
| `ack.body` | Hello {firstName},\n\nThank you for contacting {brokerage}. We have received your request and a member of our team will reply.\n\n{brokerage} |

The four `thanks.*.body` texts and `thanks.agent.body` are the spec's success copy (section 8). No text promises a response time.

`ContentGroups.Describe`: add labels so these read well in admin (`form` group "Forms: shared text", `thanks` "Thank-you pages", `ack` "Confirmation email to visitors", `formerror` "Form error page"); `consent`, `note`, `save`, `expired` get plain labels.

Update set **`content-7`** (`content-6` is taken by the Rentals card rename; if `content-7` is also taken when you start, use the next free number and say so in the report) in `content-updates.json` (applies only where the stored text still equals `from`):

| Key | From | To |
| --- | --- | --- |
| `privacy.body` | `We use information you submit to respond to your inquiry.` | the text below |

```text
## What we collect
When you send a form on this website we receive what you type into it: your name, your email address or phone number, and the details of your request. We also record which page the form was sent from and, if you followed a campaign link to reach us, the campaign name in that link.

## How we use it
We use this information to respond to your request. It is stored in our website's database and sent by email to the Beautiful Day Realty team members who handle inquiries. We do not sell it, and sending a form does not add you to a mailing list.

## Cookies and tracking
This website does not use advertising or analytics trackers. One necessary cookie protects our forms from misuse.

## Service providers
Companies that host this website, deliver it over the internet and carry our email process information on our behalf.

## Your choices
To ask what we hold about you, or to have it corrected or deleted, contact us using the details on our [Contact](/contact) page.
```

This text is a **draft for the owner's approval** (gate G3). If Cloudflare Web Analytics or any other tracker is ever switched on, the "Cookies and tracking" paragraph must be revised first.

## 9. Visibility rules (each one tested)

1. Schema gate off: no form on any page, no admin query, pages render as before S6.
2. The `Agent` field appears only when at least one agent is public, and lists only public agents. A non-public slug in `?agent=` is ignored on GET and refused on POST.
3. No lead value appears in any URL, redirect, page title, log line or thank-you page. The only query value written by the site is the agent slug.
4. Mail is attempted only when configured; an acknowledgement only when the switch is on.
5. A phone example or placeholder is never rendered as if it were the firm's number; the form uses no `placeholder` attributes at all.
6. `/thanks/*` is `noindex` and is not linked from navigation.

## 10. Accessibility

- Every control has a visible `<label for>` (or `legend` for the radio group); no placeholder text stands in for a label.
- "(required)" is text inside the label, explained by `form.required.note` before the form.
- Correct `type`, `inputmode` and `autocomplete` per 4.2 (WCAG 1.3.5).
- Errors: summary with `role="alert"` and links to each field; inline message programmatically tied with `aria-describedby`; `aria-invalid="true"`; messages say how to fix the problem; color is never the only signal (the "Error:" prefix and the border). The page title starts with "Error:" on a failed post.
- Values are preserved on error (WCAG 3.3.7 redundant entry); nothing times out silently (the expired-token path keeps every value).
- Targets: inputs 48 px, radio labels 44 px, button 52 px (existing rules).
- The honeypot is off-screen, `aria-hidden`, `tabindex="-1"`, with a label that tells a user who does reach it to leave it empty.
- No CAPTCHA, no time limit under 2 hours, no script.
- The 429 and 400 responses are plain, readable text or a normal page.

## 11. Tests to add

`tests/BeautifulDay.Tests` (unit unless marked I = integration over `SiteFactory`):

1. `LeadGuardTests`: every row of 5.2, boundaries at exactly 3 s and exactly 2 h.
2. `LeadFormTokenTests`: round trip; tampered token unreadable; token for another slug is invalid.
3. `LeadValidatorTests`: every rule of 4.2 for each of the four forms (data-driven), trimming, max lengths, unknown select value.
4. `LeadMailTests`: notify body contains each filled field once and no blank label; subject has no line break even when the name does; `ReplyTo` only for a valid email; ack contains neither the message nor the phone; admin link uses the admin host.
5. `CsvTests`: quoting, embedded quotes and line breaks, formula guard for each trigger character.
6. `MailSettingsTests`: blank, `REPLACE` placeholder, bad From, port 465 default security, `log` only in Development.
7. `OutboxBackoffTests`: the backoff table; `FailedUtc` after attempt 8.
8. I `LeadPostTests` (one per form): a valid post stores one lead with its fields, `Extra`, source path, UTM values and consent text, and redirects (302) to `/thanks/{slug}`; posting the same token again stores nothing more.
9. I `LeadValidationPageTests`: an invalid post answers 200 with the error summary linked to field ids, `aria-invalid`, inline messages, every value echoed, and a title starting "Error:"; nothing stored.
10. I agent rules: `?agent=` with a public slug preselects; with an unknown slug renders no name and no selection; a POST with a non-public slug is refused; the field is absent when nobody is public.
11. I spam: honeypot filled → 302 to the thank-you page, lead stored as `Spam` with reason, no outbox row; a post under 3 s → the same (tests inject a `TimeProvider`).
12. I expired token → 200, `form.error.expired`, values kept, nothing stored.
13. I rate limit: with `Permits` lowered to 3 by configuration, the 4th post answers 429 with `Retry-After`; a GET is never limited; another form path shares the same budget.
14. I mail off: lead stored, zero outbox rows, dashboard shows the mail warning. Mail on (fake `IEmailSender`, `Email:Host`/`From` set): `Notify` row created and sent after `DrainAsync`; agent row when the chosen agent has an email; no `Ack` with the switch off, one with it on.
15. I failing sender: lead stays stored once, `Attempts` increases, `LastError` set, a later drain with a working sender sends it; no second lead.
16. I save failure (context factory replaced by one whose save throws): 200 with `form.error.save`, values kept, no redirect.
17. I thank-you page: each slug renders its copy with `noindex`; unknown slug is 404; `?agent=` names only a public agent.
18. I antiforgery: a post without the token answers 400 and shows `formerror.headline`, not the not-found headline.
19. I no lead value in any `Location` header (assert on every redirect in tests 8 and 11).
20. I admin: list filters and paging; detail shows `Extra` with labels; status and notes save; "Not spam"; delete removes lead and outbox rows; export requires sign-in, has the BOM, applies the filter and the formula guard; test-mail form reports success and failure; all `/admin/leads*` routes are covered by the existing admin guard test (authorization attribute, admin host only).
21. I schema gate (`ProductionSiteFactory` variant whose database is migrated only up to `AddAgents`): the app starts; `/contact` has no `<form>`; `/admin/leads` shows the notice; the dashboard shows the notice; `/internal/diag` says off. Then apply the migration, advance the injected clock 31 seconds: the form appears. A second variant with an unrelated pending migration cannot be built cheaply; instead unit-test the split in `StartupChecks` with a list of names.
22. `GuardTests`: no `placeholder=` attribute in `LeadForm.razor`; `Leads` has no column whose name contains `Ip`; the migration file `*_AddLeads.cs` contains no `AlterColumn`, `DropColumn`, `DropTable` or `Sql(`.
23. `ProductionTests`: with no `Email:*` settings the production configuration passes the startup checks.

`tests/BeautifulDay.A11y`: add `/contact`, `/home-valuation`, `/showing`, `/relocation-guide`, `/thanks/contact` to `PublicRoutes`; a test that submits each form empty and runs axe on the error state at 1280 and 375; keyboard test (Tab reaches every control in visual order, the honeypot is skipped); 320 px and 200 % text reflow on `/contact` with errors showing; admin sweep adds `/admin/leads`, a detail page and `/admin/leads/mail`.

## 12. Implementation order

1. Entities, `SiteDbContext`, migration `AddLeads` (read it), `make-schema.ps1`. Guard test 22.
2. `TimeProvider`, `LeadSchema`, `StartupChecks` split, `/internal/diag` line. Test 21 (unit part).
3. `LeadForms` registry, `LeadValidator`, `LeadGuard`, `LeadFormToken`. Tests 1 to 3.
4. `LeadForm.razor`, CSS, the four pages, content keys, `content-7`, `Thanks.razor`, friendly 400. Tests 8 to 12, 16 to 19.
5. Rate limiter and body cap. Test 13.
6. MailKit, `MailSettings`, `IEmailSender`, `LeadMail`, `OutboxDrainer`, `OutboxWorker`, `/internal/run/outbox`. Tests 4, 6, 7, 14, 15, 23.
7. Admin: list, detail, delete, export, mail status, dashboard panel, settings checkbox, `ContentGroups` labels, `LaunchChecklist` G4. Tests 5, 20.
8. Schema-gate integration test (21), accessibility tests, full run of both test projects.
9. Docs: `DEPLOYMENT_RUNBOOK.md` (replace the guessed `Email:*` template with section 6.1's keys; note that `AddLeads` is optional at startup; smoke-test lines for the forms), `BROKERAGE_SITE_DESIGN.md` section 5 pointer to this file. Slice report.

## 13. Release notes for the owner

- **Database:** this release contains one new migration, `AddLeads` (two new tables, nothing existing is changed). Import `.local\schema.sql` in the monsterasp panel when convenient. **The site starts and works with or without the import**; until it is imported the four request pages look as they do today (no form), and the forms appear by themselves about 30 seconds after the import. No redeploy is needed.
- **Mail:** nothing is required for the forms to work. Inquiries are saved and listed under **Inquiries** in admin. To be emailed about new inquiries: (1) add to the server's `appsettings.Local.json`: `"Email": { "Host": "…", "Port": 587, "User": "…", "Password": "…", "From": "info@beautifuldayrealty.com" }` (values from the monsterasp mail panel; the From mailbox must exist); (2) in admin, Site settings, "Send new inquiries to": enter the address or addresses; (3) in admin, Inquiries, Email status: send a test message. No redeploy is needed. SPF/DKIM for the sending domain should be in place before relying on it.
- **Inquiries received before mail is set up are not emailed later**; open them in admin (each has a "Send notification" button).
- **Confirmation emails to visitors are off.** Turn them on in Site settings only after the mailbox works and you have read the text under Content, "Confirmation email to visitors".
- **Privacy policy:** the draft was replaced with a description of what the forms do. Please read it (Content, privacy). Gate G3 stays open until you approve it and set the privacy version.
- **Spam:** suspected spam is kept for 30 days under the Spam filter, never emailed. If a real person lands there, open it and choose "Not spam".
- **Agents receive a copy** of an inquiry addressed to them only when the agent has an email address entered under Team (never shown publicly).
- **Cloudflare:** leave "Email Address Obfuscation" off (see S10); it is unrelated to the forms but breaks displayed email links on a site with no script.
- Open decision recorded here, not blocking: the rate limit is 10 posts per address per 10 minutes.
