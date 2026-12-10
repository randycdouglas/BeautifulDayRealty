# S17: the listing search follows the Appearance choice

Design: `RealEstateMLS/docs/B2_S17_APPEARANCE_SYNC_DESIGN.md`. No change to site.css, signature.css, public markup or golden files.

## How it works
- Saving an Appearance choice (use a theme, or switch back to Classic) stores it as before, then sends `POST {Search:ApiBaseUrl}/internal/tenants/{Search:Tenant}/appearance` with `{ "theme": "<key>" }` and the `X-Internal-Token` header (`Search:SettingsToken`). The wait is at most 4 seconds and the outcome never blocks the save.
- The search site's answer must be 200 and echo the same theme. Only then is the content block `site.theme.search` saved (admin-only, hidden from the content editor, never seeded).
- Pending means the active theme differs from `site.theme.search` (missing counts as `classic`).
- `SearchAppearanceWorker` retries a pending push 20 seconds after start, then every `Search:AppearanceRetrySeconds` (default 300; 0 turns it off). It does nothing when the connection settings are missing.
- /admin/appearance (only when the connection is configured) shows "The listing search uses the same look." or a pending notice, and an "Update the listing search now" button. The page makes no search request when it is only viewed.

## Files
`Common/SearchAppearanceClient.cs`, `Themes/SearchAppearanceSync.cs`, `Themes/SearchAppearanceWorker.cs`, `Themes/ThemeSettings.cs` (ack helpers), `Program.cs` (client `search-appearance`, 10 s, no redirects), tests in `SearchAppearanceSyncTests.cs`.

## Release
Publish BDR (no new settings). Check /admin/appearance. If the search site does not know the look yet, the page says to tell your web developer; the push succeeds once the search site is released.
