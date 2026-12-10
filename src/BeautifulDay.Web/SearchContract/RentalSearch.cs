using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.SearchContract;

/// <summary>
/// The owner's choice for the Rentals page search button (S15): all rentals in the listing area, or only the brokerage's own.
/// The choice is an admin-only content block (never edited in the content editor). Anything but "ours" means all.
/// </summary>
public static class RentalSearch
{
    public const string ModeKey = "rentals-search.mode", Ours = "ours", All = "all";

    public static bool IsAdminOnlyKey(string key) => key == ModeKey;

    public static string Mode(SiteSnapshot snap) => snap.Block(ModeKey) == Ours ? Ours : All;

    public static string Query(SiteSnapshot snap) => Mode(snap) == Ours ? "type=rental&ours=1" : "type=rental";
}
