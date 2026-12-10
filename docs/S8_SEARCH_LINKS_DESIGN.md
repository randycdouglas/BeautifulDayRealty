# S8 design: search links

Written 2026-12-08 by the architect for a Sonnet implementer. Built after S6, S5 and S7. Read `docs/contracts/SEARCH_URL_CONTRACT.md` (**refreshed in this design commit to the frozen version 1**, a verbatim copy of `RealEstateMLS/docs/SEARCH_URL_CONTRACT.md`), `BROKERAGE_SITE_DESIGN.md` (BD) section 6, `V3_IMPLEMENTATION_PLAN.md` section 3.3, and `S5_COMMUNITIES_DESIGN.md`. **Where this file and BD, `BUILD_SLICES.md` or the V1/V3 amendments disagree, this file wins.** American English throughout.

The listing search is a separate service in another repository. **Do not modify, reference or build anything in `RealEstateMLS`.** You may read `RealEstateMLS/src/ListingSearch.Contract/SearchQuery.cs` to understand the service's behavior; this site's code is its own implementation, bound only by the contract and its test vectors.

`search.beautifuldayrealty.com` **is not live**. Everything here must be safe with the search address blank, and nothing may probe the address from the server.

## 1. What S8 delivers

- `SearchContract/SearchQueryWriter` and `SearchContract/SearchLinkBuilder`, passing all 17 contract vectors.
- Search links on the home hero (already there, now with the return link), `/buy`, the not-found page and community pages. **Every one of them is absent, or falls back to an internal page, while `SearchBaseUrl` is blank.**
- Admin: a "Test link" beside the search settings; a "Search link" field on each community.
- `Search:DefaultBaseUrl` for Production becomes blank (S-2).
- **No migration.**

## 2. Decisions

| # | Decision | Why |
| --- | --- | --- |
| S-1 | No "Search Homes" item in the header (V1 amendment stands). Touchpoints: home hero first button ("Explore properties"), `/buy` hero ("Search Homes"), not-found page ("Search Homes"), community hero ("Search {Name} homes") | V1/V3 |
| S-2 | `appsettings.Production.json`: `Search:DefaultBaseUrl` changes from `https://search.beautifuldayrealty.com` to `""`. This key only seeds a brand-new settings row; the live database is untouched by it | The service does not exist yet; a fresh database must not ship a dead link. The owner enters the address in admin when the search site answers (gate G8) |
| S-3 | The site never checks from the server whether the search address answers. Safety comes from the setting being blank until the owner sets it, plus the admin "Test link" | A server-side probe adds latency, a failure mode and an outbound dependency to every page |
| S-4 | `returnUrl` is the canonical origin plus the **path** of the current page, never its query string | No tracking parameters or anything typed by a visitor leaves the site |
| S-5 | A community's search query is stored canonical in block `community-{slug}.search` and is **re-validated every time it is read**; an invalid stored value behaves as blank | The generic Content screen can edit any block; the reader must not trust it |
| S-6 | `Common/SearchLinks.cs` is deleted; its one caller (`Home.razor`) and its tests move to the builder | V3 amendment |
| S-7 | Search links open in the same tab, are ordinary anchors through `ExternalLink` (hidden text "property search, external site"), and carry no `target` | Spec section 7 |
| S-8 | Only `/search` queries can be stored for a community; preset (`/homes/{slug}`) and listing links are built by the builder (the vectors need them) but nothing in the UI uses them yet | BD section 6 |


L10-A note on S-3: the Listing area admin page (`/admin/search-area`) calls the search service from the server, using only server configuration (`Search:ApiBaseUrl`, `Search:SettingsToken`). Public pages still never call it; a guard test enforces that.

## 3. Data (no migration)

- Existing settings, unchanged: `SiteSettings.SearchBaseUrl`, `SearchAccountKey`, `SearchSendReturnUrl`.
- New block per community, created by the community editor when filled: `community-{slug}.search` (canonical query string without `?`, at most 1,000 characters).
- `Community` (S5) gains `string? SearchQuery`: the block's value passed through `SearchQueryWriter.Canonicalize`; null when blank or invalid.

## 4. `SearchContract/` (new folder, namespace `BeautifulDay.Web.SearchContract`)

### 4.1 `SearchContractInfo`

`public const string Version = "1";`

### 4.2 `SearchQueryWriter`

```csharp
public sealed record CanonicalResult(string? Query, string? Error);      // Query "" is valid ("no filters")

public static class SearchQueryWriter
{
    /// Canonical query string (contract section 5) from raw name/value pairs, in any order. Values are unencoded; a list value is items joined by commas.
    public static string Write(IEnumerable<KeyValuePair<string, string>> fields);

    /// For admin: accepts a query string ("city=Houma&maxPrice=200000", with or without "?") or a full https URL whose path is /search.
    /// Strips account, returnUrl and page; drops unknown parameters; returns the canonical form or a reason it was refused.
    public static CanonicalResult Canonicalize(string? input);
}
```

Canonical rules, which must match the service (contract sections 4 and 5 and the version 1 change-log line):

1. **Order:** `q`, `city`, `zip`, `subdivision`, `parish`, `minPrice`, `maxPrice`, `beds`, `baths`, `type`, `status`, `minSqft`, `maxSqft`, `minLot`, `maxLot`, `minYear`, `maxYear`, `stories`, `garage`, `features`, `open`, `days`, `reduced`, `ours`, `bbox`, `sort`, `view`, `page`, then `account`, then `returnUrl`.
2. **Parsing a raw query string:** split on `&`, then at the first `=`; the first non-empty occurrence of a name wins; `+` is a space; percent-decoding with UTF-8; a part that cannot be decoded is used as written. A literal comma separates list items; `%2C` is part of an item.
3. **Text** (`q`): control characters removed, trimmed, at most 200 characters; empty is absent.
4. **Text lists** (`city`, `zip`, `subdivision`, `parish`): each item cleaned as text, at most 100 characters; empty items dropped; at most 20 items; **client order kept**.
5. **Enum lists** (`type`: house, condo, townhouse, multi, land, mobile, commercial, rental; `status`: active, pending, sold, coming; `features`: waterfront, pool, new, fenced, elevated): lower-cased, unknown values dropped, de-duplicated, written **in the order listed here**. `status` equal to exactly `active`, or empty, is omitted.
6. **Single enums:** `sort` (newest, price-asc, price-desc, sqft-desc, beds-desc, updated, lot-desc, year-desc; default newest) and `view` (list, grid, map; default list): lower-cased; unknown or default is omitted.
7. **Whole numbers** (parsed as invariant-culture decimals, clamped, then floored): `minPrice`/`maxPrice` 0 to 1,000,000,000; `beds` 0 to 20; `minSqft`/`maxSqft` 0 to 100,000; `minYear`/`maxYear` 1700 to 2100; `stories` 0 to 10; `garage` 0 to 10; `days` 1 to 3,650; `page` 1 to 10,000 (1 is omitted). Not a number: absent.
8. **Decimals:** `baths` 0 to 20 rounded to 1 place; `minLot`/`maxLot` 0 to 100,000 rounded to 4 places; written with format `0.####`, invariant culture (so `2.50` is `2.5` and `3.0` is `3`).
9. **Ranges** (`minPrice`/`maxPrice`, `minSqft`/`maxSqft`, `minLot`/`maxLot`, `minYear`/`maxYear`): when both are present and inverted, swap them.
10. **Flags** (`open`, `reduced`, `ours`): present as `1` only when the value is exactly `1`.
11. **`bbox`:** four invariant-culture numbers `west,south,east,north`; longitudes clamped to ±180, latitudes to ±90, rounded to 6 places, south/north swapped when inverted, written with format `0.######`; anything else is absent.
12. **Encoding:** each value (each list item separately) with `Uri.EscapeDataString` (RFC 3986, space is `%20`, never `+`); list items joined with a literal comma.
13. Unknown parameters are dropped. With nothing left the result is the empty string and the link has no `?`.

`Canonicalize(input)`:

| Input | Result |
| --- | --- |
| Blank | `Query = ""`, no error (clears the field) |
| Longer than 2,000 characters, or contains a control character | Error: "That is too long to be a search link." / "Remove the line breaks and try again." |
| Starts with `http://` | Error: "The address must start with https://." |
| Starts with `https://`: must parse as an absolute URL with path exactly `/search` | Otherwise error: "Paste a search results address (one whose path is /search), or just the part after the question mark." A path starting `/homes/` or `/listing/` gets: "Preset and listing pages cannot be stored here. Run the search you want on the search site and paste the results address." |
| Anything else | Treated as a query string (leading `?` removed) |

Then rules 1 to 13 are applied with `account`, `returnUrl` and `page` removed. If the input had at least one `name=value` part and the canonical result is empty: error "No search filter was recognized in that text. Check the parameter names against the search site's address." The stored value is the canonical string.

### 4.3 `SearchLinkBuilder`

```csharp
public sealed record SearchTarget(string BaseUrl, string AccountKey, bool SendReturnUrl)
{
    /// Null when no usable https origin is configured (then no search link exists anywhere).
    public static SearchTarget? From(SiteSettings s);
}

public static class SearchLinkBuilder
{
    public static string Home(SearchTarget t, string? returnUrl = null);                               // {base}/
    public static string Results(SearchTarget t, string? canonicalQuery, string? returnUrl = null);    // {base}/search[?query]
    public static string Preset(SearchTarget t, string slug, string? canonicalQuery = null, string? returnUrl = null);   // {base}/homes/{slug}
    public static string Listing(SearchTarget t, string listingId, string? addressSlug = null, string? returnUrl = null); // {base}/listing/{id}[/{slug}]

    /// The return link for a page of this site, or null when one must not be sent.
    public static string? ReturnUrlFor(string? canonicalOrigin, string path);
    public static bool IsAcceptableReturnUrl(string? url);
}
```

- `SearchTarget.From`: trims `SearchBaseUrl`; null unless `SettingsValidator.IsHttpsOrigin`. `AccountKey` is trimmed and lower-cased and kept only when it is 1 to 64 characters of `a-z`, `0-9`, `-`, `_`; otherwise it is treated as blank (the service would drop it anyway).
- Every method appends, after the query: `account={key}` when the key is not blank, then `returnUrl={encoded}` when `t.SendReturnUrl` is true and `IsAcceptableReturnUrl(returnUrl)`. Separator is `?` for the first parameter and `&` after. The whole return URL is encoded as one value with `Uri.EscapeDataString` (vector 12: `https%3A%2F%2Fwww.example-realty.com%2Fareas%2Fhouma%3Fx%3D1`).
- `IsAcceptableReturnUrl` (contract section 6): absolute, scheme exactly `https`, a DNS host name (not an IP address, not `localhost`, not ending `.local` or `.internal`), no user info, no control characters, at most 2,000 characters. Anything else is silently left off (vector 17).
- `ReturnUrlFor(origin, path)`: `origin.TrimEnd('/') + "/" + path.TrimStart('/')` with the query and fragment of `path` removed; null when the result fails `IsAcceptableReturnUrl`. In Development (`https://localhost:7101`) this is null, so no `returnUrl` is sent.
- `Preset` slug and `Listing` id and address slug are path segments: encode each with `Uri.EscapeDataString`; a blank slug or id throws `ArgumentException` (programming error; no UI calls these yet).
- No method ever returns a link for a null target: callers get the target first and render nothing when it is null. No Razor file concatenates a search URL (guard test).

## 5. Components and pages

### 5.1 `Components/Shared/SearchLink.razor` (new)

```razor
@* A link into the listing search. Renders nothing when no search address is configured. *@
<SearchLink Class="button" Query="@community.SearchQuery">Search Houma homes</SearchLink>
```

Parameters: `Query` (canonical query or null: null or empty links to the search home), `Class`, `ChildContent`, `Arrow` (default true: appends `<span aria-hidden="true">&nbsp;↗</span>`). It injects `SiteContent`, `IConfiguration` and `NavigationManager`, builds `SearchTarget.From(settings)`; when null it renders nothing; otherwise an `ExternalLink` with `Destination="property search"` whose href is `Results(...)` when `Query` has content, else `Home(...)`, with `returnUrl = ReturnUrlFor(Site:CanonicalOrigin, current path)`.

### 5.2 Touchpoints

| Page | Markup | With `SearchBaseUrl` blank |
| --- | --- | --- |
| Home hero, first button | Keep the existing `if`: target not null → `ExternalLink Class="button"` "Explore properties ↗" with href `SearchLinkBuilder.Home(target, returnUrl)`; else `<Cta Href="/buy">Explore properties</Cta>` | Links to `/buy` (never hidden, never a dead link) |
| `/buy` hero | `<Actions><SearchLink Class="button">Search Homes</SearchLink></Actions>` | No button; the hero has no actions (`.actions:not(:has(a))` already hides the empty wrapper) |
| Not-found page | `<SearchLink Class="button button--secondary">Search Homes</SearchLink>` after "Contact us" | Absent |
| `/communities/{slug}` hero | `<SearchLink Class="button" Query="@community.SearchQuery">Search @community.Name homes</SearchLink>` | Absent |

With the address set and a community's query blank or invalid, its button links to the search home (BD section 6). The link text always says where it goes; the hidden text adds "(property search, external site)".

No `<form>` targets the search service and there is no `<input type="search">` anywhere (guard test). No redirect endpoint. No chips.

### 5.3 Admin

- `SettingsEdit.razor`, fieldset "Listing search": under the three fields, when the **saved** settings give a non-null `SearchTarget`: `<p class="field__hint">Test link: <a href="{Home(target, null)}" rel="noopener noreferrer">{href}</a>. Open it. If the search site does not load, clear the address above and save; every search link on the site disappears until you set it again.</p>`. When the saved address is blank: "No search address is set. The home page's first button goes to the Buy page, and no other search link is shown." Add to the account-key hint: "Lower-case letters, digits, hyphen or underscore." and validate that shape in `SettingsValidator` ("The account key may contain only lower-case letters, digits, hyphens and underscores.").
- `CommunityEdit.razor` (S5): new field **Search link** (`SearchQuery`, single-line, max 2,000), hint: "Optional. Run the search you want on the search site, then paste the results address here (or just the part after the question mark). It is saved in a standard form. Leave blank to link to the search home page." On save: `Canonicalize`; an error is shown on the field and blocks the save; success stores the canonical string in `community-{slug}.search` (blank clears it). Under the field, when a target and a stored query exist: "Test link: {Results(target, query, null)}".
- `ContentGroups`/`PagesList` filters from S5 already hide `community-*`.
- `LaunchChecklist` G8: unchanged logic; detail text when blank becomes "No search address is set, so the home page button goes to the Buy page and no other search link shows."

## 6. Configuration and seed

- `appsettings.Production.json`: `"Search": { "DefaultBaseUrl": "" }` (S-2).
- The existing seeder test "a fresh database created with the Production configuration has `SearchBaseUrl = https://search.beautifuldayrealty.com`" is rewritten: with the Production configuration it is **blank**; a test-only configuration value still proves the key is honored.
- `ARCHITECTURE.md` sections 4 and 5 and BD section 2: update the sentences that say production defaults to the search address.
- No content keys, no update set.

## 7. Visibility rules (each one tested)

1. `SearchBaseUrl` blank or not an https origin: the HTML of **every** public route contains no link whose host is not this site's other than the footer's social links, and specifically none containing "search."; home's first button is `/buy`.
2. Address set: home, `/buy`, not-found and each public community carry exactly one search link each.
3. `returnUrl` is present only when `SearchSendReturnUrl` is on and the canonical origin is an acceptable https origin; its value is the canonical URL of the current page's path.
4. `account` is present only when a valid key is set.
5. An invalid stored community query links to the search home, never to a malformed URL.

## 8. Accessibility

- Search links are real anchors with text; the arrow is `aria-hidden`; the hidden text announces the destination and that it is an external site (handoff section 10: "identify external destination").
- Same tab; no new window.
- Admin: the new field has a label, a hint tied with `aria-describedby`, and errors in the standard pattern. The test link is plain text with a link, not a button.
- The external search site's own accessibility is tested in the other repository.

## 9. Tests to add

`tests/BeautifulDay.Tests`:

1. `SearchContractVectorTests`: a data-driven theory with **all 17 vectors** from the contract's section 7, each expressed as structured input (kind: home / results / preset / listing; fields in the order given; base; account; return URL) and the exact expected string. Vector 5 feeds `maxPrice` before `city`; vector 6 the inverted prices; vector 7 the defaults; vector 8 `features` before `type` with `land, house`; vector 10 an unknown parameter; vector 17 the `http` return URL.
2. `SearchQueryWriterTests`: each rule of 4.2 beyond the vectors: `+` as space; `%2C` inside an item; duplicate names (first non-empty wins); enum case and duplicates; clamps at each limit; decimals (`baths=2.50` → `2.5`, `minLot=0.25000` → `0.25`); inverted lot and year ranges; flags other than `1`; `bbox` valid, inverted latitudes, three numbers; `sort`/`view` defaults omitted; `page` 1 omitted; 21 list items cut to 20; control characters removed.
3. `CanonicalizeTests`: every row of the table in 4.2; `account`, `returnUrl`, `page` stripped; a full URL on any https host with path `/search`; canonical output is idempotent (canonicalizing it again returns the same string).
4. `SearchLinkBuilderTests` (replaces `SearchLinksTests`): `SearchTarget.From` for blank, non-https, with a path, with a trailing slash; account key shapes; `IsAcceptableReturnUrl` for http, IP address, `localhost`, `.local`, `.internal`, user info, 2,001 characters; `ReturnUrlFor` strips query and fragment; separators `?` and `&` in each combination of query, account and return URL.
5. `SearchPagesTests` (I): rule 1 over every public route with the address blank (sweep the same route list the dead-link test uses, with communities and one guide published); rules 2 to 5 with the address set (`https://search.example.com`), including a community with query `city=Houma` → `https://search.example.com/search?city=Houma&returnUrl=https%3A%2F%2F…%2Fcommunities%2Fhouma`, a community with a blank query → search home, and one whose stored block is garbage → search home.
6. Admin (I): saving a pasted full URL stores the canonical query; an invalid paste is refused with its reason and keeps the typed text; the test link appears only with a saved valid address; the account-key shape is validated.
7. Seeder: Production configuration gives a blank `SearchBaseUrl`.
8. `GuardTests`: no `.razor` file other than `SearchLink.razor`, `Home.razor` and the two admin editors mentions `SearchLinkBuilder`; no `.razor` file under `Components/Pages`, `Components/Shared` or `Components/Layout` contains the literal `/search?` or `returnUrl=`; no public page contains `<input type="search"` or a `<form` whose `action` is absolute; `docs/contracts/SEARCH_URL_CONTRACT.md` states "Contract version: 1" and `SearchContractInfo.Version` equals it; `Common/SearchLinks.cs` no longer exists.

`tests/BeautifulDay.A11y`: with the address set in the test database, axe on `/buy` and a community page (the new buttons); the no-foreign-origin-**requests** test must still pass (a link is not a request).

End-to-end (brokerage page → search → "Back to" link) **cannot be run**: the service is not deployed. Record it as deferred to gate G8 in the slice report.

## 10. Implementation order

1. `SearchContractInfo`, `SearchQueryWriter`. Tests 2, 3.
2. `SearchLinkBuilder`, `SearchTarget`. Tests 1, 4.
3. `SearchLink.razor`; home, `/buy`, not-found, community pages; delete `SearchLinks.cs`; move its tests. Test 5.
4. `Community.SearchQuery`; community editor field; settings test link and account-key validation. Test 6.
5. Production default to blank; seeder test; guard tests. Tests 7, 8.
6. Docs: `ARCHITECTURE.md` (sections 1.3, 4, 5), BD (sections 2, 6), `DEPLOYMENT_RUNBOOK.md` (G8 wording; smoke-test line "with the search address blank the home button goes to /buy"). Slice report with the deferred end-to-end check.

## 11. Release notes for the owner

- **Database:** no change. Nothing to import for this slice.
- **Before publishing:** open admin, Site settings, "Listing search". **If the search address field holds `https://search.beautifuldayrealty.com`, clear it and save**, because that site is not live yet and the home page's first button would lead nowhere. (This release also stops new databases from being seeded with that address.) With the field blank, "Explore properties" goes to the Buy page and no other search button appears.
- **When the search site is live:** enter its address in the same field, save, and click the Test link shown under it. Search buttons then appear on the home page, the Buy page, the not-found page and each community page, each carrying a "back to this site" link.
- **Per community:** under Communities you can paste a search results address so "Search Houma homes" opens that exact search.
- **In the search service (other project):** its return-host allowlist must list `beautifuldayrealty.com`, or the "Back to" link will not show there.
- The end-to-end click-through test is deferred until the search site exists (launch gate G8).
