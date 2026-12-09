using System.Globalization;
using System.Text;

namespace BeautifulDay.Web.SearchContract;

/// <summary>The canonical query string, or the reason an input was refused. A <see cref="Query"/> of "" is valid and means "no filters".</summary>
public sealed record CanonicalResult(string? Query, string? Error);

/// <summary>
/// Writes the canonical query string of the listing-search contract (sections 4 and 5, version 1). This is this site's own implementation,
/// bound only by the contract and its test vectors.
/// </summary>
public static class SearchQueryWriter
{
    private static readonly string[] TypeValues = ["house", "condo", "townhouse", "multi", "land", "mobile", "commercial", "rental"];
    private static readonly string[] StatusValues = ["active", "pending", "sold", "coming"];
    private static readonly string[] FeatureValues = ["waterfront", "pool", "new", "fenced", "elevated"];
    private static readonly string[] SortValues = ["newest", "price-asc", "price-desc", "sqft-desc", "beds-desc", "updated", "lot-desc", "year-desc"];
    private static readonly string[] ViewValues = ["list", "grid", "map"];

    private const int MaxText = 200, MaxItem = 100, MaxItems = 20, MaxInput = 2000;

    /// <summary>Canonical query string (contract section 5) from raw name/value pairs, in any order. Values are unencoded; a list value is items joined by commas.</summary>
    public static string Write(IEnumerable<KeyValuePair<string, string>> fields) =>
        Build(fields.Select(f => (f.Key, f.Value)), static v => v);

    /// <summary>
    /// For admin: accepts a query string ("city=Houma&amp;maxPrice=200000", with or without "?") or a full https URL whose path is /search.
    /// Strips account, returnUrl and page; drops unknown parameters; returns the canonical form or a reason it was refused.
    /// </summary>
    public static CanonicalResult Canonicalize(string? input)
    {
        var text = (input ?? "").Trim();
        if (text.Length == 0) return new("", null);
        if (text.Length > MaxInput) return new(null, "That is too long to be a search link.");
        if (text.Any(char.IsControl)) return new(null, "Remove the line breaks and try again.");
        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) return new(null, "The address must start with https://.");

        string query;
        if (text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Host.Length == 0)
                return new(null, "Paste a search results address (one whose path is /search), or just the part after the question mark.");
            if (uri.AbsolutePath.StartsWith("/homes/", StringComparison.Ordinal) || uri.AbsolutePath.StartsWith("/listing/", StringComparison.Ordinal))
                return new(null, "Preset and listing pages cannot be stored here. Run the search you want on the search site and paste the results address.");
            if (uri.AbsolutePath != "/search")
                return new(null, "Paste a search results address (one whose path is /search), or just the part after the question mark.");
            query = uri.Query;
        }
        else
        {
            query = text;
        }

        query = query.TrimStart('?');
        var pairs = ParsePairs(query);
        var canonical = Build(pairs.Where(p => p.Name is not ("account" or "returnUrl" or "page")), Decode);
        if (canonical.Length == 0 && pairs.Count > 0)
            return new(null, "No search filter was recognized in that text. Check the parameter names against the search site's address.");
        return new(canonical, null);
    }

    /// <summary>Splits on &amp; and at the first =; the value stays encoded (a literal comma separates list items, %2C does not).</summary>
    private static List<(string Name, string Value)> ParsePairs(string query)
    {
        var list = new List<(string, string)>();
        foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = part.IndexOf('=');
            if (eq < 0) continue;
            list.Add((Decode(part[..eq]), part[(eq + 1)..]));
        }
        return list;
    }

    /// <summary>Percent-decoding as an HTML form sends it: + is a space. A part that cannot be decoded is used as written.</summary>
    internal static string Decode(string value)
    {
        try { return Uri.UnescapeDataString(value.Replace('+', ' ')); }
        catch (UriFormatException) { return value; }
    }

    private static string Build(IEnumerable<(string Name, string Value)> pairs, Func<string, string> decode)
    {
        var raw = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, value) in pairs)
        {
            if (value.Length > 0 && !raw.ContainsKey(name)) raw[name] = value; // the first non-empty occurrence wins
        }

        string? Text(string name) => raw.TryGetValue(name, out var v) ? Clean(decode(v), MaxText) : null;
        List<string> Items(string name) => raw.TryGetValue(name, out var v) ? v.Split(',').Select(x => decode(x)).ToList() : [];
        List<string> TextList(string name) => Items(name).Select(x => Clean(x, MaxItem)).Where(x => x is not null).Select(x => x!).Take(MaxItems).ToList();
        List<string> EnumList(string name, string[] allowed)
        {
            var given = Items(name).Select(x => x.Trim().ToLowerInvariant()).ToHashSet();
            return allowed.Where(given.Contains).ToList();
        }
        string? Choice(string name, string[] allowed, string fallback)
        {
            var v = Text(name)?.ToLowerInvariant();
            return v is not null && allowed.Contains(v) && v != fallback ? v : null;
        }
        decimal? Number(string name, decimal min, decimal max) =>
            raw.TryGetValue(name, out var v) && decimal.TryParse(decode(v).Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var n) ? Math.Clamp(n, min, max) : null;
        decimal? Whole(string name, decimal min, decimal max) => Number(name, min, max) is { } n ? Math.Floor(n) : null;
        decimal? Rounded(decimal? v, int places) => v is null ? null : Math.Round(v.Value, places, MidpointRounding.AwayFromZero);
        string Num(decimal v) => v.ToString("0.####", CultureInfo.InvariantCulture);
        bool Flag(string name) => raw.TryGetValue(name, out var v) && decode(v).Trim() == "1";
        (decimal? Low, decimal? High) Ordered(decimal? a, decimal? b) => a is { } x && b is { } y && x > y ? (b, a) : (a, b);

        var output = new List<(string Name, string Value)>();
        void Add(string name, string? encoded) { if (!string.IsNullOrEmpty(encoded)) output.Add((name, encoded)); }
        string Join(IEnumerable<string> items) => string.Join(",", items.Select(Uri.EscapeDataString));
        void AddList(string name, List<string> items) { if (items.Count > 0) Add(name, Join(items)); }
        void AddNum(string name, decimal? v) { if (v is not null) Add(name, Num(v.Value)); }

        if (Text("q") is { } q) Add("q", Uri.EscapeDataString(q));
        AddList("city", TextList("city"));
        AddList("zip", TextList("zip"));
        AddList("subdivision", TextList("subdivision"));
        AddList("parish", TextList("parish"));
        var (minPrice, maxPrice) = Ordered(Whole("minPrice", 0, 1_000_000_000), Whole("maxPrice", 0, 1_000_000_000));
        AddNum("minPrice", minPrice); AddNum("maxPrice", maxPrice);
        AddNum("beds", Whole("beds", 0, 20));
        AddNum("baths", Rounded(Number("baths", 0, 20), 1));
        AddList("type", EnumList("type", TypeValues));
        var status = EnumList("status", StatusValues);
        if (!(status.Count == 0 || status is ["active"])) AddList("status", status);
        var (minSqft, maxSqft) = Ordered(Whole("minSqft", 0, 100_000), Whole("maxSqft", 0, 100_000));
        AddNum("minSqft", minSqft); AddNum("maxSqft", maxSqft);
        var (minLot, maxLot) = Ordered(Rounded(Number("minLot", 0, 100_000), 4), Rounded(Number("maxLot", 0, 100_000), 4));
        AddNum("minLot", minLot); AddNum("maxLot", maxLot);
        var (minYear, maxYear) = Ordered(Whole("minYear", 1700, 2100), Whole("maxYear", 1700, 2100));
        AddNum("minYear", minYear); AddNum("maxYear", maxYear);
        AddNum("stories", Whole("stories", 0, 10));
        AddNum("garage", Whole("garage", 0, 10));
        AddList("features", EnumList("features", FeatureValues));
        if (Flag("open")) Add("open", "1");
        AddNum("days", Whole("days", 1, 3650));
        if (Flag("reduced")) Add("reduced", "1");
        if (Flag("ours")) Add("ours", "1");
        if (raw.ContainsKey("bbox") && Bbox(Items("bbox")) is { } bbox) Add("bbox", bbox);
        Add("sort", Choice("sort", SortValues, "newest"));
        Add("view", Choice("view", ViewValues, "list"));
        if (Whole("page", 1, 10_000) is { } page && page != 1) Add("page", Num(page));

        return string.Join("&", output.Select(o => o.Name + "=" + o.Value));
    }

    private static string? Bbox(List<string> parts)
    {
        if (parts.Count != 4) return null;
        var n = new decimal[4];
        for (var i = 0; i < 4; i++)
        {
            if (!decimal.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out n[i])) return null;
        }
        decimal Lat(decimal v) => Math.Round(Math.Clamp(v, -90, 90), 6, MidpointRounding.AwayFromZero);
        decimal Lon(decimal v) => Math.Round(Math.Clamp(v, -180, 180), 6, MidpointRounding.AwayFromZero);
        var (south, north) = Lat(n[1]) <= Lat(n[3]) ? (Lat(n[1]), Lat(n[3])) : (Lat(n[3]), Lat(n[1]));
        string F(decimal v) => v.ToString("0.######", CultureInfo.InvariantCulture);
        return string.Join(",", new[] { F(Lon(n[0])), F(south), F(Lon(n[2])), F(north) });
    }

    private static string? Clean(string value, int max)
    {
        var text = new StringBuilder(value.Length);
        foreach (var c in value) if (!char.IsControl(c)) text.Append(c);
        var trimmed = text.ToString().Trim();
        if (trimmed.Length > max) trimmed = trimmed[..max].TrimEnd();
        return trimmed.Length == 0 ? null : trimmed;
    }
}
