# Remaining slices: release plan (S6, S5, S7, S8, S9, S10)

Written 2026-12-08 by the architect. Companion to the six slice designs. S11 (newsletter) is deferred by the owner and is not part of this plan.

## 1. Schema: one import, and it does not block the publish

| Slice | Design | Migration | Tables / columns |
| --- | --- | --- | --- |
| S6 Lead capture | `S6_LEAD_CAPTURE_DESIGN.md` | **Yes: `AddLeads`** | New tables `Leads` and `OutboxEmails`. Nothing existing is altered |
| S5 Communities | `S5_COMMUNITIES_DESIGN.md` | No | Stored in existing `SitePages` and `ContentBlocks` |
| S7 Guides | `S7_GUIDES_DESIGN.md` | No | Stored in existing `SitePages` and `ContentBlocks` |
| S8 Search links | `S8_SEARCH_LINKS_DESIGN.md` | No | Existing settings plus one content block per community |
| S9 Site notice | `S9_SITE_NOTICE_DESIGN.md` | No | Five content blocks |
| S10 SEO and hardening | `S10_SEO_HARDENING_DESIGN.md` | No | None |

**Total for everything that remains: one migration (`AddLeads`), one import of `.local/schema.sql`.**

Why it does not block publishing: S6 makes `AddLeads` an *optional* migration at startup (S6 section 3.3). A release that contains it starts normally on a database that has not been imported yet. Until the import, the four request pages look exactly as they do now (no form) and admin says the inquiry forms are waiting for the database update; everything else in the release works. Within about 30 seconds of the import the forms switch on by themselves, with no redeploy and no restart. Any *other* missing migration still stops the start, as before.

Either order is therefore safe:

- **Import first, publish second** (the runbook's normal order): the currently running build ignores the two extra tables.
- **Publish first, import later**: the site runs without forms until the import.

Rollback is equally safe: the previous build runs against a database that already has the two new tables. Never run a migration down.

## 2. Recommended batching

**Build all six slices, commit one commit per slice, publish once at the end.**

1. Build in order S6, S5, S7, S8, S9, S10; after each: full build with zero warnings, both test projects green, slice report, one commit (`S6 Lead capture`, …).
2. After S10: `pwsh scripts\release-check.ps1` (build, tests, `.local\schema.sql`, local publish folder, package checks). It uploads nothing.
3. Publish with `scripts\publish-prod.ps1` (the only script that deploys; it needs the Web Deploy password the owner saved with `scripts\save-deploy-password.ps1`).
4. Smoke test (runbook section 3.1, plus the lines S10 adds).
5. The owner imports `.local\schema.sql` in the monsterasp panel whenever convenient, before or after step 3.

An earlier intermediate publish (for example after S6 alone) is possible for the same reason and needs no extra import, but there is no need for it; one release means one smoke test and one backup.

Before publishing, as always: back up the database and the media folder in the panel (runbook section 2, step 2). Only the owner can do this.

## 3. What the release does on first start

| Effect | Visible result |
| --- | --- |
| Seeder inserts the new content blocks and page rows (insert-missing only; no edit is overwritten) | New text keys in admin, Content |
| `content-7` replaces the one-sentence privacy draft, only if it was never edited | A fuller **draft** privacy policy (gate G3 stays open) |
| Communities Houma, Bayou Cane, Thibodaux are public, text-only; West End hidden | "Explore" in the header; three community pages; a "Life along the bayou" band on home |
| Six guides exist as **drafts** | Nothing public. Admin, Guides lists them for review |
| Lead capture | Off until `AddLeads` is imported; then four forms. Inquiries are stored and listed in admin. No mail until configured |
| Search links | None while the search address is blank; home's first button goes to `/buy` |
| Notice | Nothing until the owner writes one |
| Security headers and CSP | On every response |
| Indexing | **Unchanged: closed.** `Site:LaunchApproved` stays `false` |

## 4. Owner actions (none blocks the build; the first two affect what visitors see)

| # | Action | When | If not done |
| --- | --- | --- | --- |
| 1 | **Check admin, Site settings, "Search service address" is blank** (the search site is not live). A quick outside check: the home page's "Explore properties" button should point to `/buy` | Before or right after publishing | If it still holds `https://search.beautifuldayrealty.com`, the home button, the Buy page and community pages link to a site that does not answer |
| 2 | **Import `.local\schema.sql`** in the monsterasp panel (idempotent; adds `Leads` and `OutboxEmails`) | Any time | Request pages show no form; inquiries cannot be sent through the site |
| 3 | Mail: create the `info@beautifuldayrealty.com` mailbox, add `Email:Host/Port/User/Password/From` to the server's `appsettings.Local.json`, enter "Send new inquiries to" in admin, send the test message (Inquiries, Email status) | When ready; no redeploy | Inquiries are saved and visible in admin only; nobody is emailed |
| 4 | Cloudflare: turn **Email Address Obfuscation** and **Rocket Loader** off | Once | The site already asks Cloudflare not to rewrite pages; if Cloudflare still does, displayed email addresses break |
| 5 | Review and publish guides, one at a time (read the preview, open every source link, set the reviewed date, tick Published) | When ready | Guides stay hidden; "Read Our Guides" links stay hidden |
| 6 | Read the draft privacy policy; when approved, set the privacy version in Site settings (G3) | Before launch | Gate stays open |
| 7 | Decide on the three public community pages (C-2). Untick Published to hide any | Any time | They stay public, text-only |
| 8 | Launch (indexing) | Separate decision | Site stays closed to search engines |

## 5. What cannot be done autonomously

- Importing the schema, editing the server's `appsettings.Local.json`, creating the mailbox, Cloudflare settings, the panel backup: owner only.
- Anything in the production admin (clearing the search address, publishing guides, approving the privacy policy): the agents do not sign in to production.
- End-to-end search test (site → search → "Back to" link): the search service is not deployed (gate G8).
- Lighthouse / PageSpeed on the live address, a screen-reader pass, 400 % zoom judgment: manual, on the launch checklist.
- The launch commit: only on the owner's explicit instruction.

## 6. Preconditions for the implementers

- **Start from a clean tree.** At design time the working tree held uncommitted changes that are not part of this design (the Rentals card rename: `content.json`, `content-updates.json` set `content-6`, `V3Tests.cs`, two docs). They must be committed or discarded by whoever owns them before S6 starts. S6's own update set is therefore `content-7`.
- NuGet access for one new package (MailKit, S6). Fallback in S6 decision L-9.
- The Playwright browser is already installed for `tests/BeautifulDay.A11y`.
- Network lookups: S7 checks about fifteen official source addresses (S7 section 9.7); it has a no-network fallback.
- Do not modify anything in the `RealEstateMLS` repository.
- American English in all new UI text, comments and identifiers.
