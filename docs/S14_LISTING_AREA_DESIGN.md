# S14: listing area admin page

The design lives in the search repository: `RealEstateMLS/docs/L10A_LISTING_AREA_DESIGN.md`, section 4 (BDR). This file only points to it.

Built: `Common/SearchAreaClient.cs`, `Components/Admin/SearchArea.razor` (route `/admin/search-area`, nav link "Listing area" after "Site settings"), `scripts/make-server-settings.ps1`, tests in `tests/BeautifulDay.Tests/SearchAreaAdminTests.cs`. No migration, no new package.
