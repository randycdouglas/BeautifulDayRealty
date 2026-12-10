# Deployment runbook (monsterasp.net, Windows/IIS)

Target: `https://www.beautifuldayrealty.com` (canonical), `https://beautifuldayrealty.com` (301 to www), `https://admin.beautifuldayrealty.com/admin` (admin). Database: a monsterasp MSSQL database (assume reachable only from the hosted site, not from your PC). Search (`search.beautifuldayrealty.com`) is a separate service in the RealEstateMLS repo and is deployed separately; this site only links to it.

Steps marked **(verify)** depend on monsterasp's panel and could not be checked from the repository; confirm them on the first test deploy. Nothing here is done automatically: no deploy happens without the owner's instruction.

**Deployed is not launched.** The owner decided (2026-12-08) to deploy early. Until `Site:LaunchApproved` is `true` the site answers visitors who know the address but tells every robot to stay away (`X-Robots-Tag: noindex, nofollow`, `noindex` meta, `robots.txt` `Disallow: /`). Launch (section 5, gate G7) is the separate act of setting that flag. **Do not deploy a build older than slice D1** (`BUILD_SLICES.md`): before D1 a production database renders empty pages, the apex is not redirected, and the site is indexable.

Modelled on the Storefront.Design runbook, simplified: one site, one database, no payments, no WebSockets (static SSR, no Blazor circuit).

## 0. Decisions to settle before starting

1. **Admin host = a second binding on the same site, not a separate monsterasp site.** The architecture serves `/admin` and `/account` from the same application and gates them with `Admin:Hosts` (other hosts get 404 for those paths). A separate monsterasp "subdomain site" would be an independent, empty site with its own folder, so it cannot work. `admin.beautifuldayrealty.com` must be attached to the **same** site as `www`. **(verify)** that your monsterasp plan allows several domain bindings on one site and that a *third-level* name on your own domain can be added as a binding (the limit that counts "subdomain slots" is the one to check). If it cannot, fallback: serve admin from `www` at `/admin` by setting `Admin:Hosts` to `www.beautifuldayrealty.com` (weaker separation; an architecture decision, ask before doing it).
2. **Apex redirect: the application does it** (slice D1, `Site:RedirectHosts`): `beautifuldayrealty.com` gets a 301 to the same path and query on `www`. **Leave monsterasp's "redirect all domains to one" disabled, permanently**: it would also redirect `admin.beautifuldayrealty.com` and the `siteasp.net` test address. A Cloudflare redirect rule is optional; if you add one it must match the apex host only (section 1.3).
3. **DNS provider: Cloudflare** (decided; see the appendix). Path A in section 1.3 is kept only for reference.
4. **Key and media folders.** From D1 the app persists data-protection keys to `DataProtection:KeyPath` and checks `Media:Path` (uploaded photographs, from S3). Defaults in `appsettings.Production.json`: `App_Data/keys` and `App_Data/media` under the site folder. Outside Development the app refuses to start when either is missing or not writable (section 1.6).
5. **Content.** Production content comes from the application, not from SQL: at every start the seeder inserts rows that are missing and never changes or deletes an existing row. The imported script carries schema only. Nothing edited in admin is ever overwritten by a redeploy.
6. **Proxy trust.** The app trusts `X-Forwarded-Proto` and `CF-Connecting-IP` only from the networks in `ForwardedHeaders:KnownNetworks` (Cloudflare's published ranges, shipped in `appsettings.Production.json`). Review the list against `https://www.cloudflare.com/ips/` about once a year; a stale list fails safe (a new Cloudflare range is simply not trusted, so visitors through it share one rate-limit bucket).

## 1. One-time setup

### 1.1 Site and runtime

1. In the monsterasp panel open the website you created. Set the runtime to **.NET 10** (**verify**: if only .NET 9 is offered, stop; the app targets net10.0, and a self-contained publish is the fallback). Hosting mode in-process (default of the generated `web.config`).
2. Datacenter: **USA** (the audience is Louisiana; this cannot always be changed later, **verify**).
3. Note the site id (`siteNNNNNN`), the Web Deploy host (`siteNNNNNN.siteasp.net`) and the Web Deploy user. You will need them for the publish profile.

### 1.2 Bindings (domains)

Add all three names as bindings of the **one** site: `www.beautifuldayrealty.com`, `beautifuldayrealty.com`, `admin.beautifuldayrealty.com`. **(verify)** the panel's wording (Domains / Bindings) and whether each needs a DNS check first. `AllowedHosts` in `appsettings.Production.json` lists exactly these (plus `*.siteasp.net` so the host's own test URL works); remove that last entry after launch if you want to be strict. Any other host name, including the bare IP address, gets 400.

What each host serves (from D1):

| Host | Behaviour |
| --- | --- |
| `www.beautifuldayrealty.com` | The public site. The only host that can ever be indexable |
| `beautifuldayrealty.com` | 301 to `https://www.beautifuldayrealty.com` + same path and query |
| `admin.beautifuldayrealty.com` | Before S3: plain 404 `Not found` for every page; only `/healthz`, `/robots.txt` and static files answer. From S3: `/` redirects to `/admin`, which redirects to sign-in (`/account/login`); `/admin`, `/account`, `/media/` and static files answer; every other path is still the plain 404. Never indexable. `/admin` and `/account` are 404 on `www` and on `siteasp.net` |
| `site115684.siteasp.net` | The public site, reached directly (not through Cloudflare), for checking a deploy. Never redirected, never indexable |

Keep the panel's **"redirect all domains to one" disabled** (decision 2).

### 1.3 DNS

Needed records (the target value comes from the panel; **verify** whether it is an IP for A records or a hostname for CNAME):

| Name | Type | Value | Purpose |
| --- | --- | --- | --- |
| `www` | A or CNAME | monsterasp target | canonical site |
| `@` (apex) | A (or Cloudflare flattened CNAME) | monsterasp target | redirected to www |
| `admin` | A or CNAME | monsterasp target | admin binding |
| `search` | per the search service's own runbook | | not part of this deploy |

**Path A, DNS stays at the registrar.** Add the records above in the registrar's DNS page. The apex cannot be a CNAME at most registrars, so use the A record. For the apex-to-www 301 use the registrar's "URL forwarding / redirect" if it offers one (forward `beautifuldayrealty.com` to `https://www.beautifuldayrealty.com`, permanent, keep path); otherwise bind the apex to the site and rely on the app's apex redirect (decision 2). Keep any existing MX/SPF/DKIM records untouched.

**Path B, move DNS to Cloudflare** (the architecture assumes Cloudflare in front: `CF-Connecting-IP` for rate limiting and a redirect rule). Add the domain to Cloudflare (Free), copy its two nameservers to the registrar, wait for "Active". Recreate the records above (proxied/orange cloud once the site works), copy any existing MX/mail records exactly. Rules, Redirect Rules: `http.host eq "beautifuldayrealty.com"` to dynamic `concat("https://www.beautifuldayrealty.com", http.request.uri.path)` (preserve query string), status 301. SSL/TLS mode **Full (strict)** only once the host presents a valid certificate for each name (section 1.4); otherwise Full. **(verify)** that monsterasp can issue a certificate while the name is proxied (it may need the record DNS-only until issued). If Cloudflare Web Analytics is turned on later, the CSP must be widened (architecture section 3); leave it off for launch.

Cloudflare settings this deployment relies on:

- `admin` record present and **proxied** like `@` and `www` (an unproxied admin host still works, but its requests then come from untrusted addresses).
- SSL/TLS mode **Full (strict)**. Never Flexible.
- **Always Use HTTPS: on** (the app also redirects; this saves a round trip to the origin).
- **HSTS at Cloudflare: off.** The application sends the header (`Security:HstsDays`, 30 days until launch, then 365; no subdomains, no preload, because the search service lives on a sibling subdomain run by another application); two sources would disagree.
- **Scrape Shield: Email Address Obfuscation off. Speed: Rocket Loader off. No automatic Web Analytics (RUM) injection.** The site forbids all script (Content Security Policy `script-src 'none'`), so these features cannot work and would only cause console errors and "[email protected]" in place of addresses. The application also sends `Cache-Control: ... no-transform` on every HTML page, which asks Cloudflare not to rewrite the page, but switching the features off is the clean fix. Check once, and again if the zone's defaults are ever reset.
- The redirect rule above is optional. If present, its expression must be exactly `http.host eq "beautifuldayrealty.com"`; it must never match `admin` or `www`.
- No Page Rule, Transform Rule or Worker that rewrites `robots.txt` or strips `X-Robots-Tag`. Leave "Crawler Hints", "AI bots" managed `robots.txt` and similar features off until launch so the application's `robots.txt` is the one served.
- Do not cache HTML at the edge (the default); "Cache Everything" would serve stale pages after an admin edit.

### 1.4 SSL

In the panel enable the free certificate (or Let's Encrypt) for each of the three bindings. **(verify)** wording. Then confirm `https://` works on each name and that HTTP redirects to HTTPS. The app also redirects to HTTPS and sends HSTS outside Development (D1). If the site loops on redirects: add `"Security": { "HttpsRedirect": false, "Hsts": false }` to the server's `appsettings.Local.json` (takes effect without a redeploy), read `/internal/diag` (section 3.1), and tell the architect what it shows.

**Certificate renewal behind the proxy (verify).** Let's Encrypt certificates last 90 days. Note the expiry date of each of the three certificates now and check that it has moved forward about a month before that date. If renewal fails because validation cannot reach the site through Cloudflare, the options are: ask monsterasp how their renewal validates; switch the record to DNS-only for the renewal; or install a Cloudflare Origin CA certificate if the panel accepts a custom certificate. If monsterasp says the *application* must serve `/.well-known/acme-challenge/`, that is a code change: tell the architect.

### 1.5 Database

1. Add the MSSQL database (add-on). Create it, set a strong password, and copy the connection string from the panel. **(verify)** the server name, database name, user, and whether `TrustServerCertificate=True` or `Encrypt=False` is needed.
2. Assume the database is reachable only from the hosted site. Do **not** try to run `dotnet ef database update` from your PC.
3. Create `appsettings.Local.json` **on the server** (never in git, never published; the project excludes it from publish and `.gitignore` covers it). Use the panel's File Manager or FTP to put it in the site root, next to `BeautifulDay.Web.dll`:

```json
{
  "ConnectionStrings": {
    "Default": "Server=REPLACE;Database=REPLACE;User Id=REPLACE;Password=REPLACE;TrustServerCertificate=True;MultipleActiveResultSets=true"
  },
  "Admin": {
    "Email": "REPLACE_FIRST_ADMIN_EMAIL",
    "Password": "REPLACE_12+_CHAR_PASSWORD"
  },
  "Email": {
    "Host": "REPLACE", "Port": 587, "User": "REPLACE", "Password": "REPLACE", "From": "REPLACE"
  },
  "LeadCapture": {
    "RateLimit": { "Permits": 10, "WindowMinutes": 10 }
  },
  "Internal": {
    "JobToken": "REPLACE_LONG_RANDOM_STRING_AT_LEAST_32_CHARACTERS"
  }
}
```

Before S3 only `ConnectionStrings` and `Internal` are read. **From the S3 release `Admin:Email` and `Admin:Password` are read too** (section 2.1); the `Email` block is read from the S6 release (below); leave it out until you have a mailbox to send from, and the site still stores every inquiry. `Admin:Password` must be at least 12 characters; if it is shorter, or `Admin` is missing, the site still starts but nobody can sign in, and the log says so (never with the value). **The connection string, with its password, belongs in this file and nowhere else**: never in `appsettings.json` or `appsettings.Production.json`, which are tracked by git and published (a test fails the build if one appears there). Do not put `Site:LaunchApproved` in this file; launch is a commit (section 5).

**Email (S6).** `Email:Host`, `Email:Port` (587, STARTTLS; port 465 implicit TLS is not supported by the built-in client), `Email:User`, `Email:Password` and `Email:From` (a mailbox on a domain with SPF, DKIM and DMARC in place). The values are read on every use, so editing `appsettings.Local.json` takes effect without a redeploy. If any is blank, still says REPLACE, or `From` is not an address, mail is treated as off: inquiries are stored and shown in admin under Inquiries, and no email is queued. `Email:Host` = `log` is for local development only and is ignored in Production. `LeadCapture:RateLimit` is optional (defaults 10 posts per 10 minutes per client address, across the four forms).

**AddLeads is optional at startup (S6).** The site starts and serves every page without the `AddLeads` migration applied; the four forms then do not render and the phone and email show instead, and `/internal/diag` says `lead capture: off (AddLeads pending)`. Import the regenerated `schema.sql` (it is idempotent) and within about 30 seconds the forms appear, with no restart. Smoke test after the import: open `/contact`, send a test inquiry, confirm the thank-you page, find it under Admin, Inquiries, use Send test email on the Inquiries mail page, and delete the test inquiry. `appsettings.Local.json` is loaded after every other source. Alternative: environment variables with double underscores (`ConnectionStrings__Default`), if the panel offers them (**verify**). Remove `Admin:Password` after the first admin exists. The file is safe from Web Deploy because the profile uses `SkipExtraFilesOnServer`; because it lives in the site folder, also keep a copy in your password manager.

### 1.6 Key folder and media folder

- `DataProtection:KeyPath` (default `App_Data/keys`): protects antiforgery tokens and, from S3, the admin sign-in cookie. Losing it signs everyone out; back it up.
- `Media:Path` (default `App_Data/media`): uploaded photographs (S3; the database stores file names and sizes only). Each upload is stored only as WebP copies (`{random}-{width}.webp`; the original is not kept) and served by the app at `/media/{name}`. Back it up together with the database; restore both together. Uploads need the image library SkiaSharp: its native file (`libSkiaSharp.dll`) is part of the publish output under `runtimeswin-x64
ative` (and x86/arm64); if the host runs the app pool as 32-bit or blocks loading native DLLs, an upload answers "Photograph processing is not available on this server" and nothing else breaks. The request size limit must allow 15 MB (IIS default `maxAllowedContentLength` is 30,000,000 bytes, enough; Cloudflare Free allows 100 MB).

The defaults are relative to the site folder; the app creates them at first start. They survive a redeploy **only because** the publish profile sets `SkipExtraFilesOnServer` and the publish output contains no `App_Data` folder. Never publish with "remove additional files at destination" ticked, and never use a profile without that setting (section 1.7). Nothing under `App_Data` is served over HTTP. The Storefront project runs the same way on this host.

If the panel offers a writable folder outside the site folder (**verify**), prefer it: put the two absolute paths under `DataProtection:KeyPath` and `Media:Path` in the server's `appsettings.Local.json`.

The app proves the folders are writable at every start (it writes and deletes a probe file) and refuses to start otherwise, naming the folder. `/internal/diag` shows the resolved paths.

### 1.7 Web Deploy

1. In the panel enable Web Deploy and copy host, site name and user/password. **(verify)** wording.
2. Use the committed profile `src/BeautifulDay.Web/Properties/PublishProfiles/BeautifulDayRealty-WebDeploy.pubxml` (already filled for `site115684`). The password is **not** saved in the file; Visual Studio asks for it, or pass `-p:Password=...` on the command line. Never commit a saved password (`*.pubxml.user` is git-ignored). Do not use a profile imported from the panel or generated by Visual Studio (`site115684-WebDeploy.pubxml`): it saves the password, does not exclude `App_Data`, and opens the plain-HTTP apex address. Delete it, or leave it untracked.
3. The profile publishes `Release`, keeps extra server files (`SkipExtraFilesOnServer`), and takes the app offline during the copy (`app_offline.htm`).

### 1.8 First admin and first start

Production never migrates on its own; the schema comes from the script (section 2, step 4). At each start outside Development the app:

1. checks its configuration, the two folders and the database (reachable, no migration missing). On any failure it **refuses to start** and the visitor sees IIS's `500.30`; the reason is one message beginning `Startup checks failed:` with a line per problem (how to read it: section 4);
2. inserts seed content that is missing (pages, copy blocks, the settings row, the first FAQs). Existing rows are never changed, so this is safe on every restart and redeploy;
3. from S3: creates the first admin from `Admin:Email`/`Admin:Password` when no admin exists.

First deploy order: create the server's `appsettings.Local.json` (1.5) → import the schema script → publish → smoke test (section 3.1).

## 2. Every release

1. **Verify locally.** Run the release check from the repository root; it builds (0 warnings), runs both test projects, writes `.local\schema.sql`, publishes to the local folder `.local\publish` and checks the package (no `appsettings.Local.json`, no `App_Data`, the seed photographs and fonts present, `appsettings.Production.json` unlaunched and secret-free). It never uploads anything and never calls `publish-prod.ps1`:
   ```powershell
   pwsh -NoProfile -ExecutionPolicy Bypass -File scripts\release-check.ps1
   ```
   (`-SkipA11y` leaves out the browser tests.) The folder can be run locally with `dotnet .local\publish\BeautifulDay.Web.dll` under `ASPNETCORE_ENVIRONMENT=Development` (LocalDB); request `/healthz` and `/`. IIS in-process hosting itself can only be exercised where IIS or IIS Express is installed; the same build shape is already running on the host.
2. **Back up** the database in the panel (Backups) and the media folder. Note the time. **(verify)**
3. **Generate the schema script** from the repo root:
   ```powershell
   pwsh scripts\make-schema.ps1
   ```
   It writes `.local\schema.sql`: idempotent, UTF-8 **without BOM** (the panel's importer rejects a BOM). Safe to run repeatedly; it applies only migrations the database lacks. Read it once for anything destructive (`DROP`, column changes) before importing.
4. **Import the script** in the panel: Database, Import SQL (or Run T-SQL / WebMSSQL for small scripts). **(verify)** that the importer accepts `GO` separators; if not, paste in pieces split at `GO`. Confirm `__EFMigrationsHistory` lists every migration. **Run the script before publishing the app** (the new app needs the new schema).
5. **Publish.** Visual Studio: Publish, profile `BeautifulDayRealty-WebDeploy`, enter the Web Deploy password. Or:
   ```powershell
   dotnet publish src\BeautifulDay.Web -c Release -p:PublishProfile=BeautifulDayRealty-WebDeploy -p:Password=<web deploy password>
   ```
   Check that the publish output contains `appsettings.Production.json` (without secrets) and **not** `appsettings.Local.json` and no `App_Data` folder.
6. **Smoke test**: section 3.1 while unlaunched; section 3.1 and 3.2 once launched.

If step 4 is skipped or incomplete, the app refuses to start and names the missing migrations; import the script and the next request starts it. No data script is ever imported: content arrives through the seeder (decision 5).

### 2.1 The S3 release (admin, settings, content and media)

What is new on the server in this release, and nothing else:

1. **Schema.** One new migration, `AddIdentityAndMedia`: the sign-in tables (`AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims`) and a unique index on `Media.FileName`. Back up, run `pwsh scripts\make-schema.ps1`, import `.local\schema.sql` (idempotent; it applies only this migration to the existing database), and confirm `__EFMigrationsHistory` lists `AddIdentityAndMedia`. Do this **before** publishing: the new build refuses to start while the migration is missing.
2. **Settings to add** to the server's `appsettings.Local.json` (first admin only; nothing else changes):
   ```json
   "Admin": {
     "Email": "REPLACE_FIRST_ADMIN_EMAIL",
     "Password": "REPLACE_12+_CHAR_PASSWORD"
   }
   ```
   `Admin:Hosts` (`admin.beautifuldayrealty.com`) and `Media:Path` (`App_Data/media`) are already in `appsettings.Production.json`. No new folder: `App_Data/media` is created at first start (the same startup check that already covers it), next to `App_Data/keys`. Generate the password in the password manager; do not reuse another password and do not write it in chat.
3. **Publish** as usual (section 2, step 5). The first start creates the role `Admin` and the first admin from the two settings, because no admin exists yet. Nothing is written to the log except that it happened.
4. **First sign-in.** Open `https://admin.beautifuldayrealty.com/` (it redirects to `/admin`, then to the sign-in page). Sign in with `Admin:Email` and the password. Five wrong passwords lock the account for 15 minutes. Then open **Password** and change it to one only you know.
5. **Remove `Admin:Password`** from the server's `appsettings.Local.json` (keep `Admin:Email` or remove both). It is only read when no admin exists, so removing it changes nothing about the account. Do not remove the account's row.
6. **Smoke test** (section 3.1, including the three admin lines), then in admin: edit a headline under Content, redeploy, confirm it survived; upload a test photograph under Photos, confirm it shows at `/media/...` and that the files are in `Media:Path` and not beside the binaries; set it as a page's hero photograph and check the page; sign in, redeploy once, and confirm you are still signed in (the key ring is persisted).
7. **Open items this release does not close:** the dashboard will say "Not ready to launch" until the gates in section 5 are met. Nothing here changes `Site:LaunchApproved`, the apex redirect, DNS or Cloudflare.

### 2.2 The S4 release (team)

1. **Back up** the database and the `Media:Path` folder.
2. **Schema.** One new migration, `AddAgents`: table `Agents` (unique `Slug`, two foreign keys to `Media`) and the columns `Media.FocusX` and `Media.FocusY` (default 50). Run `pwsh scripts\make-schema.ps1`, import `.local\schema.sql` (idempotent) **before** publishing, and confirm `__EFMigrationsHistory` lists `AddAgents`. The new build refuses to start while the migration is missing.
3. **Publish** as usual. The first start seeds the three agents once (`agents-1`), all **unapproved**, with the owner-confirmed phone numbers marked verified and the common service areas; it also adds the new content blocks and applies `content-3` (the home headline on two lines).
4. **Smoke test** (section 3.1). `/our-team` and the three profile URLs must answer 404, and "Our Team" must be in no navigation or footer, until someone is approved.
5. **In admin** (`https://admin.beautifuldayrealty.com/`): under **Photos** upload the four portraits (Karly's headshot, Angela's headshot, Sarah's two photographs, and the fishing photograph chosen for Karly's profile portrait) with source **Our own photo**, an alt text such as "Portrait of Karly Rodrigue", the permission note "Permission to use on the website confirmed by the owner, 2026-12-08; no photographer credit required", and a focus position (suggested: Karly 50/50, Angela 25/0, Sarah 50/25; adjust by eye). Under **Team**, open each agent, choose her card portrait (Karly: her headshot, and the fishing photograph as profile portrait; Sarah: `sarah-smith-2` as profile portrait), add a biography only if the agent supplies one, then **Review and approve**. Check the confirmation screen (role, areas, phone, portraits) before approving.
6. **Check** `/our-team`, each profile, and the home page ("Meet Karly" feature, and the agent cards once two are public). Redeploy once and confirm the portraits are still there (`App_Data/media` is left alone).
7. Update the owner-supplied table in `PHOTO_CREDITS.md` (Uploaded column).

### 2.3 The S5–S10 release (communities, guides, search links, notice, lead capture, SEO and hardening)

Planned in `REMAINING_SLICES_RELEASE_PLAN.md`; build one commit per slice, publish once.

1. **Back up** the database and the `Media:Path` folder (panel).
2. **Schema.** One new migration for the whole release, `AddLeads` (tables `Leads` and `OutboxEmails`; nothing existing is altered). `scripts\release-check.ps1` writes `.local\schema.sql`; import it in the panel (idempotent), before or after publishing. It is an *optional* migration at startup: until it is imported the four request pages show no form (the phone and email show instead) and admin says the forms are waiting for the database update; within about 30 seconds of the import the forms switch on, with no redeploy. S5 to S10 add no other schema.
3. **Check Site settings, "Search service address" is blank** until the search site is live (gate G8). If it still holds `https://search.beautifuldayrealty.com`, the home button, the Buy page and community pages link to a site that does not answer.
4. **Publish** with `scripts\publish-prod.ps1` (the only script that deploys). First start seeds the new content blocks and page rows (insert-missing only), makes Houma, Bayou Cane and Thibodaux public (text-only; West End hidden), and creates the six guides as **drafts** (nothing public until the owner publishes each in admin).
5. **Mail (optional, no redeploy).** `Email:*` in the server's `appsettings.Local.json` (section 1.5), then "Send new inquiries to" in admin and Send test email.
6. **Cloudflare** (section 1.3): Email Address Obfuscation off, Rocket Loader off.
7. **Smoke test** (section 3.1, including the forms, headers, CSP and `no-transform` lines).
8. **The site is still closed to search engines.** Nothing in this release changes `Site:LaunchApproved`. Launching is section 5.

### 2.3a The S12 release (themes)

Themes: nothing to import. Classic stays in use until the owner chooses otherwise under Appearance. No schema script, no configuration key. To look at Signature first, sign in on the admin address, open Appearance and press Preview (it opens in a new tab and only you can see it). To publish it, press "Use this theme" and then "Yes, use this theme"; "Switch back to Classic" undoes it in one click. Nothing is cached at Cloudflare for page HTML, so no purge is needed.
### 2.4 Things not done on purpose (S10)

- **No custom `web.config`.** The SDK-generated one is published as it is. A locked configuration section on shared hosting turns a header tweak into a site-wide 500.19, which is not worth the risk for removing `X-Powered-By`; the `Server` header therefore still comes from IIS. Optional follow-up, by hand with a rollback ready: try `<httpProtocol><customHeaders><remove name="X-Powered-By" /></customHeaders></httpProtocol>` and `<security><requestFiltering removeServerHeader="true" /></security>` in the server's `web.config`.
- **Lighthouse / PageSpeed is not run by the build** (the repository has no Node). The measurable budgets (CSS size, no script, fonts, hero weight, CLS, no third-party request) are tests; a PageSpeed Insights run on the live address is a launch step (section 5).
- **Link previews** use the home page photograph, or the logo if there is none (both WebP). If a platform shows previews badly, supply a 1200 × 630 JPEG and it can be wired in.

## 3. Smoke test after deploy

### 3.1 Every deploy, including the early (unlaunched) one

PowerShell, using `curl.exe` (`-I` shows headers only; nothing here follows redirects):

```powershell
curl.exe -sI https://www.beautifuldayrealty.com/                      # 200, X-Robots-Tag: noindex, nofollow, Strict-Transport-Security
curl.exe -s  https://www.beautifuldayrealty.com/healthz               # Healthy
curl.exe -s  https://www.beautifuldayrealty.com/robots.txt            # User-agent: * / Disallow: /
curl.exe -sI "https://beautifuldayrealty.com/buy?x=1"                 # 301, Location: https://www.beautifuldayrealty.com/buy?x=1
curl.exe -sI "http://beautifuldayrealty.com/buy?x=1"                  # a redirect; following it ends at the same www URL
curl.exe -sI http://www.beautifuldayrealty.com/buy                    # redirect to https, same path
curl.exe -sI https://admin.beautifuldayrealty.com/                    # before S3: 404; from S3: 302, Location: /admin
curl.exe -sI https://admin.beautifuldayrealty.com/admin               # from S3: 302 to /account/login?returnUrl=%2Fadmin
curl.exe -sI https://www.beautifuldayrealty.com/admin                 # from S3: 404 (admin is not served on www)
curl.exe -s  https://admin.beautifuldayrealty.com/healthz             # Healthy
curl.exe -sI https://site115684.siteasp.net/                          # 200, not redirected, X-Robots-Tag present
curl.exe -s -H "X-Internal-Token: <Internal:JobToken>" https://www.beautifuldayrealty.com/internal/diag   # includes "lead intake: configured" once Leads:IntakeToken is set (2.6)
```

Headers, sitemap and CSP (S10), same style:

```powershell
curl.exe -sI https://www.beautifuldayrealty.com/    # Content-Security-Policy (script-src 'none'), X-Content-Type-Options: nosniff, Referrer-Policy, X-Frame-Options: DENY, Permissions-Policy, Cross-Origin-Opener-Policy: same-origin, Strict-Transport-Security: max-age=2592000, Cache-Control: ... no-transform
curl.exe -sI https://www.beautifuldayrealty.com/no-such-page     # 404 with the same headers
curl.exe -s -o NUL -w "%{http_code}" https://www.beautifuldayrealty.com/sitemap.xml    # 404 while unlaunched
curl.exe -s https://www.beautifuldayrealty.com/robots.txt          # unlaunched: Disallow: / and no Sitemap: line
```

- `/internal/diag` shows `launch approved: no` and `indexable: no` after every deploy until launch.
- Forms: with the schema imported, `/contact` shows the form; send one test inquiry, see the thank-you page, find it in admin under Inquiries, delete it (section 1.5). Without the import the page shows the phone and email instead and `/internal/diag` says `lead capture: off (AddLeads pending)`.
- In the browser console on home, a community, a guide and `/contact`: **no Content Security Policy message and no failed request**; `view-source` shows the JSON-LD blocks in the head. An email address on `/contact` or in the footer shows as an address, not "[email protected]" (if it does not, Cloudflare Email Address Obfuscation is still on: section 1.3).
- Cloudflare check (once): Scrape Shield Email Address Obfuscation off, Rocket Loader off, no automatic Web Analytics.
- In a browser: home, `/buy`, `/sell`, `/contact` show their copy (a page with a heading and no text means seeding did not run: stop and report); the logo and fonts load; no console errors; no request to another origin; a made-up URL shows the branded 404; no redirect loop on any of the three names.
- `view-source` of home: canonical is `https://www.beautifuldayrealty.com/`, and there **is** a `noindex` robots meta.
- Read the `/internal/diag` output and record it in the appendix the first time:
  - `scheme` must be `https`. If it is `http`, the host terminates TLS in front of IIS: tell the architect (its address goes in `ForwardedHeaders:KnownProxies`).
  - `remote trusted` must be `yes` through `www` and `no` through `siteasp.net`. If it is `no` through `www`, the remote address shown is not a Cloudflare address (a host-side proxy, or a Cloudflare range missing from the list): tell the architect. Until fixed the site still works; only per-visitor rate limiting (S6) is affected.
  - `client address` through `www` must be your own public IP address.
  - `pending: 0`; both folders `writable`.
- Redeploy the same build once and repeat: content unchanged, key folder still holds the same key file (nothing was wiped).
- From S3: sign in on `admin.beautifuldayrealty.com`, edit one headline in admin, redeploy, confirm the edit survived (section 2.1, step 6).

### 3.2 Additional checks once launched (and as each slice arrives)

- `https://www.beautifuldayrealty.com/` loads over HTTPS with the logo, no console errors, no request to any other origin.
- `/healthz` answers `Healthy`.
- `http://` and `https://beautifuldayrealty.com/` (apex) 301 to `https://www.beautifuldayrealty.com/` with the path kept.
- `https://www.beautifuldayrealty.com/admin` returns 404 (admin is not served on www). `https://admin.beautifuldayrealty.com/admin` redirects to sign-in. Sign in as the first admin (section 2.1).
- Response headers: `Strict-Transport-Security`, `X-Content-Type-Options`, `Referrer-Policy`, CSP with no script sources.
- `view-source` of the home page: canonical is `https://www.beautifuldayrealty.com/...`, **no `noindex`** (production only), JSON-LD present with no empty fields. `/sitemap.xml` and `/robots.txt` list the live routes and disallow `/thanks/`, `/admin`, `/account`, `/internal`.
- A made-up URL shows the branded not-found page with a 404 status.
- Submit a test lead on each form; confirm it appears in admin Leads and (once mail is on) the notification arrives; the outbox drains.
- Upload a test photograph in admin, confirm it appears at `/media/...` and that the file is in `Media:Path`, not in the site folder; redeploy once and confirm it survives.
- Sign in, redeploy, confirm you are still signed in (key ring persisted outside the site folder).
- Search links: with the search address blank (the default), the home page's first button goes to `/buy` and no other search link shows. Once the owner sets the address, use the Test link under Site settings, "Listing search" (gate G8).
- No hidden content leaks: agents, communities, guides and testimonials marked unapproved/unpublished do not appear anywhere (page, sitemap, JSON-LD).

## 4. Rollback

- **App:** redeploy the previous build (keep the previous publish folder or tag). The profile's `EnableMSDeployBackup` also keeps a server-side backup; **(verify)** where.
- **Database:** never run migrations down. If a release's migration changed data or shape, restore the pre-release backup (and the matching media backup), and note leads received since.
- A failed start (`HTTP Error 500.30`): in the panel's File Manager edit the server's `web.config`, set `stdoutLogEnabled="true"` (and create the `logs` folder if `stdoutLogFile` names one), request the site once, and read the newest log file. Look for `Startup checks failed:`; each line under it names one thing to fix (a missing key, a folder that cannot be written, the database not answering, migrations to import). The message never contains the connection string. Turn the setting back off afterwards; the next publish also resets `web.config`. **(verify)** whether the panel has its own log viewer.
- A redirect loop: see section 1.4 (`Security:HttpsRedirect`).

## 5. Going-live checklist (launch gates, `BROKERAGE_SITE_DESIGN.md` section 10)

Admin's setup checklist reports "not ready to launch" while any gate is open.

- [ ] **G1** Brokerage phone entered and marked verified.
- [ ] **G2** Licence and brokerage disclosure line approved wording (Karly supplies it; Louisiana Real Estate Commission requirements).
- [ ] **G3** Privacy policy approved and `PrivacyVersion` set.
- [ ] **G4** Lead notification address set; production mail configured (`Email:*` in `appsettings.Local.json`), tested, SPF/DKIM/DMARC for the sending domain in place.
- [ ] **G5** Karly's profile approved (and each other agent only when confirmed).
- [ ] **G6** DNS for `www`, apex redirect and `admin` live; SSL valid on all three; `Site:CanonicalOrigin` is `https://www.beautifuldayrealty.com`.
- [ ] **G7** The owner's explicit approval to go live, recorded by the launch commit (procedure below). Do this last, after every other gate.
- [ ] **G8** `SearchBaseUrl` (blank until the search site is live; then `https://search.beautifuldayrealty.com`) answers over https and shows the firm's search, **or** clear the setting in admin so no search CTA renders. On the search side, the tenant return-host allowlist must list `beautifuldayrealty.com` (a step in the other repository).
- [ ] Facts hidden until confirmed stay hidden (no placeholder phone, no fabricated testimonials, no statistics).
- [ ] Manual accessibility pass (keyboard, 200% text, 400% zoom, 320 px, screen reader, reduced motion) and Lighthouse budgets (`ARCHITECTURE.md` section 7) on the live URL.
- [ ] Backups: confirm the panel's database backup works and that the key and media folders are copied somewhere you control.
- [ ] Rotate any credential that appeared in chat or screenshots (database password, Web Deploy password, mail password). Remove `Admin:Password` from the server's `appsettings.Local.json`. Create a second admin account.
- [ ] If the app pool idles, set an external pinger on `/healthz` or a scheduler calling `POST /internal/run/outbox` with `Internal:JobToken` (**verify** the endpoint once implemented; the panel may have a keep-alive option).
- [ ] Submit the sitemap in Google Search Console and Bing Webmaster Tools once the site is live.

### 5.1 Launch procedure (only on the owner's explicit instruction)

State: `Site:LaunchApproved` in `appsettings.Production.json` (committed, `false`). `IndexingPolicy` reads it on every request. A guard test (`Production_configuration_is_not_launched`) pins it to `false`, so an accidental flip fails the build; the launch commit changes the setting and that test's expectation together.

1. Every gate on the admin dashboard is met (its headline says "Search engines are blocked: the site is not launched." until then); guides and communities that should be public are published; the privacy policy is approved.
2. **One commit:** `Site:LaunchApproved: true`, `Security:HstsDays: 365` (both in `appsettings.Production.json`), and the guard test expectation. Message: `Launch: approved by {owner} on {date}`.
3. `pwsh scripts\release-check.ps1`, then `scripts\publish-prod.ps1`.
4. Verify on `www`: no `X-Robots-Tag`, no robots meta on home, `robots.txt` lists the four disallows and a `Sitemap:` line, `/sitemap.xml` lists the live routes (200, `application/xml`), `Strict-Transport-Security: max-age=31536000`. On `admin.` and `*.siteasp.net`: still `X-Robots-Tag: noindex, nofollow`, `Disallow: /`, `/sitemap.xml` 404. `/internal/diag` shows `launch approved: yes`; `indexable: yes` on `www` only.
5. Submit the sitemap in Google Search Console and Bing Webmaster Tools; run PageSpeed Insights on home, a community, a guide and `/home-valuation` (budgets in `ARCHITECTURE.md` section 7: Performance at least 95, Accessibility 100, LCP at most 2.0 s); do the manual accessibility pass.

### 5.2 Emergency close (no redeploy)

Add `"Site": { "LaunchApproved": false }` to the server's `appsettings.Local.json` (loaded last, wins, reloads on change). Remove the entry to reopen. That file must never hold `true`: the launch commit is the record of approval. `/internal/diag` prints the effective `launch approved` and `indexable` values; read it after every deploy.

## Appendix: this deployment's identifiers (no secrets)

- Website: `site115684` on `site115684.siteasp.net` (USA, W204), .NET 10. Bindings: `beautifuldayrealty.com`, `www.beautifuldayrealty.com`, `admin.beautifuldayrealty.com`, all with HTTPS (Let's Encrypt); HTTPS redirect on. The panel's "redirect all domains to one" is **disabled and must stay disabled**.
- DNS: Cloudflare, A `@` → `38.58.183.116`, CNAME `www` → apex, both proxied, SSL/TLS mode Full (strict). `admin` record: **(verify and record here: type, target, proxied)**.
- Certificate expiry dates (record at first deploy; see 1.4): apex …, `www` …, `admin` ….
- Cloudflare ranges in `ForwardedHeaders:KnownNetworks` copied on: 2026-12-08 from `https://www.cloudflare.com/ips-v4` (15 ranges) and `https://www.cloudflare.com/ips-v6` (7 ranges).
- First `/internal/diag` reading (scheme, remote trusted, folders): … (fill in at first deploy).
- Launch state: **not launched** (`Site:LaunchApproved` false).
- Database: MSSQL `db86170` on `db86170.databaseasp.net` (USA, S202), login `db86170`, SQL Server 2025 compatibility, local access only (reachable from the hosted site, not from a PC).
- Connection string shape (password lives only in the server's `appsettings.Local.json`, never in git):
  `Server=db86170.databaseasp.net; Database=db86170; User Id=db86170; Password=…; Encrypt=False; MultipleActiveResultSets=True;`

### 2.5 The listing area release (L10-A, after the search service has the new endpoints)

1. In the search repository, run its server-settings script so `.local\server\bdr-search-settings.json` exists (keys `Search:ApiBaseUrl`, `Search:SettingsToken`, `Search:AreaSource`).
2. Download the site's current `appsettings.Local.json` from the server (keep a copy).
3. Run `.\scripts\make-server-settings.ps1 -ServerFile <the downloaded file>`. It adds the three keys, keeps every other key, reads the file back and prints key names only (never values).
4. Upload the merged file, then publish as usual. No schema change.
5. Sign in, open Listing area. Expect "Showing now: ..." with the current counts. If it says it is not connected, a key is missing or the address is not https.

### 2.6 Listing inquiries from the search site (L8, no schema change)

Contract: `docs/contracts/LEAD_INTAKE_CONTRACT.md`. Design: `docs/S16_LISTING_INQUIRY_INTAKE.md`. Publish this release before the search site's inquiry release; until `Leads:IntakeToken` is set the intake address answers 404 and nothing changes.

1. Publish as usual. No schema change.
2. In the search repository, run its server-settings script so `.local\server\bdr-search-settings.json` has a `Leads` section (key `Leads:IntakeToken`, the same value the search site keeps as `Leads:beautifulday:Token`).
3. Download the site's current `appsettings.Local.json` from the server (keep a copy).
4. Run `.\scripts\make-server-settings.ps1 -ServerFile <the downloaded file>`. It adds the key, checks it is at least 32 characters, keeps every other key and prints key names only.
5. Upload the merged file. Check `/internal/diag` shows `lead intake: configured`.
6. After the search site is live, send a test inquiry from a listing page. It appears under Admin, Inquiries, as a "Listing inquiry"; delete the test inquiry.
