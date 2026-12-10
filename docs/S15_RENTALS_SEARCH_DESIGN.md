# S15: Rentals search link and office lookup

The design lives in the search repository: `RealEstateMLS/docs/L10R_OWN_RENTALS_DESIGN.md`, section 3 (S15).

Summary of what this repository holds:
- `SearchContract/RentalSearch.cs`: the admin-only content block `rentals-search.mode` (`ours` or `all`; anything else means all) and the query it produces (`type=rental&ours=1` or `type=rental`).
- Rentals page hero: a search button first (see S8 for the link rules), "Ask About Rentals" becomes secondary when the search address is set. With no address the page is unchanged.
- `Common/SearchOfficeClient.cs`: admin-only client for `GET/POST /internal/tenants/{Search:Tenant}/offices` on the search service (token in `X-Internal-Token`, configuration `Search:ApiBaseUrl`, `Search:SettingsToken`, `Search:Tenant`, default `beautifulday`).
- Admin page `/admin/rentals-search`: choose all rentals or own rentals, save the office ID, look up offices by name.
