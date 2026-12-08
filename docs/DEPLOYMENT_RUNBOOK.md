# Deployment runbook (monsterasp.net, Windows/IIS)

Target: `https://www.beautifuldayrealty.com` (canonical), `https://beautifuldayrealty.com` (301 to www), `https://admin.beautifuldayrealty.com/admin` (admin). Database: a monsterasp MSSQL database (assume reachable only from the hosted site, not from your PC). Search (`search.beautifuldayrealty.com`) is a separate service in the RealEstateMLS repo and is deployed separately; this site only links to it.

Steps marked **(verify)** depend on monsterasp's panel and could not be checked from the repository; confirm them on the first test deploy. Nothing here is done automatically: no deploy happens without the owner's approval (launch gate G7).

Modelled on the Storefront.Design runbook, simplified: one site, one database, no payments, no WebSockets (static SSR, no Blazor circuit).

## 0. Decisions to settle before starting

1. **Admin host = a second binding on the same site, not a separate monsterasp site.** The architecture serves `/admin` and `/account` from the same application and gates them with `Admin:Hosts` (other hosts get 404 for those paths). A separate monsterasp "subdomain site" would be an independent, empty site with its own folder, so it cannot work. `admin.beautifuldayrealty.com` must be attached to the **same** site as `www`. **(verify)** that your monsterasp plan allows several domain bindings on one site and that a *third-level* name on your own domain can be added as a binding (the limit that counts "subdomain slots" is the one to check). If it cannot, fallback: serve admin from `www` at `/admin` by setting `Admin:Hosts` to `www.beautifuldayrealty.com` (weaker separation; an architecture decision, ask before doing it).
2. **Apex redirect.** `ARCHITECTURE.md` section 3 says production 301s the apex to `www` in the app, and also as a Cloudflare redirect rule. `Program.cs` does not yet contain the app-level redirect (check before launch; add it in the slice that owns it). Until then rely on the registrar's/Cloudflare redirect (section 3).
3. **DNS provider** is not yet chosen; section 3 covers both paths.
4. **Config keys the code does not read yet.** `DataProtection:KeyPath` and `Media:Path` are placeholders in `appsettings.Production.json`; the architecture defines `App_Data/media` for uploads but names no key, and no data-protection persistence is wired yet. Before the first production start with admin sign-in, the slice that adds Identity/uploads must read these keys (`PersistKeysToFileSystem`, media root) and refuse to start in Production when they are unset (as the Storefront project does). Until then the folders are prepared but unused.

## 1. One-time setup

### 1.1 Site and runtime

1. In the monsterasp panel open the website you created. Set the runtime to **.NET 10** (**verify**: if only .NET 9 is offered, stop; the app targets net10.0, and a self-contained publish is the fallback). Hosting mode in-process (default of the generated `web.config`).
2. Datacenter: **USA** (the audience is Louisiana; this cannot always be changed later, **verify**).
3. Note the site id (`siteNNNNNN`), the Web Deploy host (`siteNNNNNN.siteasp.net`) and the Web Deploy user. You will need them for the publish profile.

### 1.2 Bindings (domains)

Add all three names as bindings of the **one** site: `www.beautifuldayrealty.com`, `beautifuldayrealty.com`, `admin.beautifuldayrealty.com`. **(verify)** the panel's wording (Domains / Bindings) and whether each needs a DNS check first. `AllowedHosts` in `appsettings.Production.json` lists exactly these (plus `*.siteasp.net` so the host's own test URL works); remove that last entry after launch if you want to be strict.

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

### 1.4 SSL

In the panel enable the free certificate (or Let's Encrypt) for each of the three bindings. **(verify)** wording. Then confirm `https://` works on each name and that HTTP redirects to HTTPS. The app also does `UseHttpsRedirection` and HSTS in production; if the site loops on redirects behind the host/Cloudflare proxy, tell the architect (forwarded-headers for scheme are specified in the architecture but not yet in `Program.cs`).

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
  "Internal": {
    "JobToken": "REPLACE_LONG_RANDOM_STRING"
  }
}
```

The `Email:*` sub-key names above are a guess until the mail slice defines them; match whatever that slice documents. `appsettings.Local.json` is loaded after every other source. Alternative: environment variables with double underscores (`ConnectionStrings__Default`), if the panel offers them (**verify**). Remove `Admin:Password` after the first admin exists. The file is safe from Web Deploy because the profile uses `SkipExtraFilesOnServer`; because it lives in the site folder, also keep a copy in your password manager.

### 1.6 Key folder and media folder (outside the site folder)

Web Deploy may delete files in the site folder, so both folders sit **outside** it, in a location the app pool can write (**verify** the writable path in the panel; monsterasp sites usually have a sibling area next to the site's `wwwroot`, or a dedicated "data"/"private" folder).

- `DataProtection:KeyPath`: for example `<account root>\bdr-keys`. Protects sign-in cookies and antiforgery tokens. Losing it signs everyone out; back it up.
- `Media:Path`: for example `<account root>\bdr-media`. Uploaded photographs (the database stores file names only). Back it up together with the database; restore both together.

Create both folders and set the absolute paths in `appsettings.Production.json` (it is published with the app, so edit and redeploy) or override them in the server's `appsettings.Local.json`. **(verify)** the app pool identity can write there by a test upload after the admin exists.

### 1.7 Web Deploy

1. In the panel enable Web Deploy and copy host, site name and user/password. **(verify)** wording.
2. Edit `src/BeautifulDay.Web/Properties/PublishProfiles/BeautifulDayRealty-WebDeploy.pubxml`: replace the three `REPLACE_SITE_ID` values. The password is **not** saved in the file; Visual Studio asks for it, or pass `-p:Password=...` on the command line. Never commit a saved password (`*.pubxml.user` is git-ignored).
3. The profile publishes `Release`, keeps extra server files (`SkipExtraFilesOnServer`), and takes the app offline during the copy (`app_offline.htm`).

### 1.8 First admin and first start

After the first deploy (section 2) the app creates the first admin from `Admin:Email`/`Admin:Password` when no admin exists. Production does not seed or migrate on its own; the schema comes from the script.

## 2. Every release

1. **Verify locally.** `dotnet build` (0 warnings, `TreatWarningsAsErrors`) and `dotnet test` on the commit being released.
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
   Check that the publish output contains `appsettings.Production.json` (without secrets) and **not** `appsettings.Local.json`.
6. **Smoke test** (section 3).

## 3. Smoke test after deploy

- `https://www.beautifuldayrealty.com/` loads over HTTPS with the logo, no console errors, no request to any other origin.
- `/healthz` answers `Healthy`.
- `http://` and `https://beautifuldayrealty.com/` (apex) 301 to `https://www.beautifuldayrealty.com/` with the path kept.
- `https://www.beautifuldayrealty.com/admin` returns 404 (admin is not served on www). `https://admin.beautifuldayrealty.com/admin` redirects to sign-in. Sign in as the first admin.
- Response headers: `Strict-Transport-Security`, `X-Content-Type-Options`, `Referrer-Policy`, CSP with no script sources.
- `view-source` of the home page: canonical is `https://www.beautifuldayrealty.com/...`, **no `noindex`** (production only), JSON-LD present with no empty fields. `/sitemap.xml` and `/robots.txt` list the live routes and disallow `/thanks/`, `/admin`, `/account`, `/internal`.
- A made-up URL shows the branded not-found page with a 404 status.
- Submit a test lead on each form; confirm it appears in admin Leads and (once mail is on) the notification arrives; the outbox drains.
- Upload a test photograph in admin, confirm it appears at `/media/...` and that the file is in `Media:Path`, not in the site folder; redeploy once and confirm it survives.
- Sign in, redeploy, confirm you are still signed in (key ring persisted outside the site folder).
- Search links: with `Search:DefaultBaseUrl` seeded, each search CTA goes to `https://search.beautifuldayrealty.com/...`; open one (gate G8).
- No hidden content leaks: agents, communities, guides and testimonials marked unapproved/unpublished do not appear anywhere (page, sitemap, JSON-LD).

## 4. Rollback

- **App:** redeploy the previous build (keep the previous publish folder or tag). The profile's `EnableMSDeployBackup` also keeps a server-side backup; **(verify)** where.
- **Database:** never run migrations down. If a release's migration changed data or shape, restore the pre-release backup (and the matching media backup), and note leads received since.
- A failed start: temporarily set `stdoutLogEnabled="true"` in the server's `web.config` to see why, then turn it back off.

## 5. Going-live checklist (launch gates, `BROKERAGE_SITE_DESIGN.md` section 10)

Admin's setup checklist reports "not ready to launch" while any gate is open.

- [ ] **G1** Brokerage phone entered and marked verified.
- [ ] **G2** Licence and brokerage disclosure line approved wording (Karly supplies it; Louisiana Real Estate Commission requirements).
- [ ] **G3** Privacy policy approved and `PrivacyVersion` set.
- [ ] **G4** Lead notification address set; production mail configured (`Email:*` in `appsettings.Local.json`), tested, SPF/DKIM/DMARC for the sending domain in place.
- [ ] **G5** Karly's profile approved (and each other agent only when confirmed).
- [ ] **G6** DNS for `www`, apex redirect and `admin` live; SSL valid on all three; `Site:CanonicalOrigin` is `https://www.beautifuldayrealty.com`.
- [ ] **G7** The owner's explicit approval to deploy/go live recorded.
- [ ] **G8** `SearchBaseUrl` (`https://search.beautifuldayrealty.com`) answers over https and shows the firm's search, **or** clear the setting in admin so no search CTA renders. On the search side, the tenant return-host allowlist must list `beautifuldayrealty.com` (a step in the other repository).
- [ ] Facts hidden until confirmed stay hidden (no placeholder phone, no fabricated testimonials, no statistics).
- [ ] Manual accessibility pass (keyboard, 200% text, 400% zoom, 320 px, screen reader, reduced motion) and Lighthouse budgets (`ARCHITECTURE.md` section 7) on the live URL.
- [ ] Backups: confirm the panel's database backup works and that the key and media folders are copied somewhere you control.
- [ ] Rotate any credential that appeared in chat or screenshots (database password, Web Deploy password, mail password). Remove `Admin:Password` from the server's `appsettings.Local.json`. Create a second admin account.
- [ ] If the app pool idles, set an external pinger on `/healthz` or a scheduler calling `POST /internal/run/outbox` with `Internal:JobToken` (**verify** the endpoint once implemented; the panel may have a keep-alive option).
- [ ] Submit the sitemap in Google Search Console and Bing Webmaster Tools once the site is live.

## Appendix: this deployment's identifiers (no secrets)

- Website: `site115684` on `site115684.siteasp.net` (USA, W204), .NET 10, HTTPS via Let's Encrypt for `beautifuldayrealty.com` and `www`, HTTPS redirect on.
- DNS: Cloudflare, A `@` → `38.58.183.116`, CNAME `www` → apex, both proxied, SSL/TLS mode Full (strict).
- Database: MSSQL `db86170` on `db86170.databaseasp.net` (USA, S202), login `db86170`, SQL Server 2025 compatibility, local access only (reachable from the hosted site, not from a PC).
- Connection string shape (password lives only in the server's `appsettings.Local.json`, never in git):
  `Server=db86170.databaseasp.net; Database=db86170; User Id=db86170; Password=…; Encrypt=False; MultipleActiveResultSets=True;`
