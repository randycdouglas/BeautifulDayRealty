using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Common;

/// <summary>The communities this build knows (S5 C-3). Each is a <c>SitePage</c> row plus content blocks; the set is fixed in code.</summary>
public static class CommunityCatalog
{
    /// <summary>The communities in display order. These are internal ids (page key, block prefix, admin URL) and never change; the public web address is separate (S13).</summary>
    public static readonly IReadOnlyList<string> Slugs = ["houma", "bayou-cane", "thibodaux", "west-end"];

    /// <summary>The two communities shown as photo tiles on the home page (V3).</summary>
    public static readonly IReadOnlyList<string> HomeFeatured = ["houma", "thibodaux"];

    public const string KeyPrefix = "community-";

    /// <summary>The block key prefix for the home page communities section and grid settings (S13).</summary>
    public const string HomeKey = "community-home";

    public static string PageKey(string slug) => KeyPrefix + slug;

    public static bool IsKnown(string slug) => Slugs.Contains(slug, StringComparer.Ordinal);

    /// <summary>True for the page keys that belong to a community; the generic admin lists leave these out.</summary>
    public static bool IsCommunityKey(string key) => key.StartsWith(KeyPrefix, StringComparison.Ordinal);
}

/// <summary>One community read from its page row and blocks.</summary>
public sealed record Community(string Slug, string Name, string? Headline, string? HeroLine, string? Body, SitePage Page)
{
    /// <summary>The public URL segment (S13); the id when a record is built by hand without one.</summary>
    public string Address { get; init; } = "";

    /// <summary>Earlier URL segments that redirect here (S13); the internal id is one when it differs from the address.</summary>
    public IReadOnlyList<string> OldAddresses { get; init; } = [];

    public string Path => "/communities/" + (Address.Length > 0 ? Address : Slug);

    /// <summary>The community's stored search query in canonical form (S8), or null when blank or invalid.</summary>
    public string? SearchQuery { get; init; }

    /// <summary>The one rule every reader uses.</summary>
    public bool IsPublic => Page.Published && Name.Length > 0 && !string.IsNullOrWhiteSpace(Headline);

    public Media? CardPhoto => PlacePhotoOk(Page.CardMedia) ? Page.CardMedia : PlacePhotoOk(Page.HeroMedia) ? Page.HeroMedia : null;

    public Media? HeroPhoto => PlacePhotoOk(Page.HeroMedia) ? Page.HeroMedia : null;

    /// <summary>A photograph may stand for a place only with a recorded source and a description (or marked decorative).</summary>
    public static bool PlacePhotoOk(Media? m) => m is not null && m.Source != MediaSource.Unknown && (m.IsDecorative || !string.IsNullOrWhiteSpace(m.Alt));
}

/// <summary>Editable web addresses (S13): making a URL segment from text and resolving every community's current and old addresses.</summary>
public static class CommunityAddresses
{
    public const int MaxLength = 60;

    public const string AddressSuffix = ".address";
    public const string OldAddressesSuffix = ".old-addresses";

    /// <summary>A URL segment from free text: lowercase letters, digits and single hyphens, at most <see cref="MaxLength"/> characters. Empty when nothing usable is left.</summary>
    public static string Slugify(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var s = text.Trim().ToLowerInvariant();
        const string prefix = "/communities/";
        if (s.StartsWith(prefix, StringComparison.Ordinal)) s = s[prefix.Length..];
        else if (s.StartsWith('/')) s = s[1..];
        if (s.EndsWith('/')) s = s[..^1];
        var sb = new System.Text.StringBuilder();
        foreach (var ch in s.Normalize(System.Text.NormalizationForm.FormD))
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            if (ch is '\'' or '’' or '.') continue;
            if (ch is (>= 'a' and <= 'z') or (>= '0' and <= '9')) sb.Append(ch);
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        var slug = sb.ToString().Trim('-');
        if (slug.Length > MaxLength) slug = slug[..MaxLength].TrimEnd('-');
        return slug;
    }

    /// <summary>
    /// Every community's current and old addresses, resolved in catalog order. <paramref name="block"/> reads a block by its full key (null when blank).
    /// The current address is the first valid of the stored address, the name made into a segment, and the id; valid means not empty,
    /// not another community's id and not an earlier community's current address. Old addresses never include any current address or another community's id.
    /// </summary>
    public static IReadOnlyDictionary<string, (string Address, IReadOnlyList<string> Old)> Resolve(IReadOnlyList<string> ids, Func<string, string?> block)
    {
        var current = new Dictionary<string, string>(StringComparer.Ordinal);
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            var key = CommunityCatalog.PageKey(id);
            var candidates = new[] { Slugify(block(key + AddressSuffix)), Slugify(block(key + ".name")), id };
            var chosen = candidates.FirstOrDefault(c => c.Length > 0 && !ids.Any(o => o != id && string.Equals(o, c, StringComparison.Ordinal)) && !taken.Contains(c)) ?? id;
            current[id] = chosen;
            taken.Add(chosen);
        }
        var claimed = new HashSet<string>(StringComparer.Ordinal);
        var result = new Dictionary<string, (string, IReadOnlyList<string>)>(StringComparer.Ordinal);
        foreach (var id in ids)
        {
            var key = CommunityCatalog.PageKey(id);
            var stored = (block(key + OldAddressesSuffix) ?? "").Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(Slugify).Where(a => a.Length > 0);
            var old = new List<string>();
            foreach (var a in stored.Append(id).Distinct(StringComparer.Ordinal))
            {
                if (a == current[id]) continue;
                if (current.Values.Contains(a, StringComparer.Ordinal)) continue;
                if (ids.Any(o => o != id && string.Equals(o, a, StringComparison.Ordinal))) continue;
                if (!claimed.Add(a)) continue;
                old.Add(a);
            }
            result[id] = (current[id], old);
        }
        return result;
    }
}

/// <summary>The home page communities section and grid layout (S13): cards in a row and card style. Absent or invalid values mean today's behavior.</summary>
public sealed record CommunityLayout(int Columns, string Cards)
{
    public const string ColumnsKey = CommunityCatalog.HomeKey + ".columns";
    public const string CardsKey = CommunityCatalog.HomeKey + ".cards";
    public const string Text = "text";
    public const string Photos = "photos";
    public const string Featured = "featured";

    public static readonly IReadOnlyList<int> ColumnChoices = [2, 3, 4];

    public static CommunityLayout Read(SiteSnapshot snap)
    {
        var columns = int.TryParse(snap.Block(ColumnsKey), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) && ColumnChoices.Contains(n) ? n : 3;
        var cards = snap.Block(CardsKey) is { } c && (c == Text || c == Photos || c == Featured) ? c : Featured;
        return new CommunityLayout(columns, cards);
    }

    /// <summary>The extra grid class; null for the default of three so existing markup is unchanged.</summary>
    public string? GridClass => Columns switch { 2 => "tile-grid--2", 4 => "tile-grid--4", _ => null };
}

public static class CommunityText
{
    /// <summary>
    /// The /communities description (S5 rule 3): the stored one, unless it names a community that is not public;
    /// then a sentence naming only public communities.
    /// </summary>
    public static string IndexDescription(SiteSnapshot snap)
    {
        var stored = snap.Page("communities")?.MetaDescription ?? "";
        var namesHidden = snap.Communities.Where(c => !c.IsPublic).Any(c => c.Name.Length > 0 && stored.Contains(c.Name, StringComparison.OrdinalIgnoreCase));
        if (!namesHidden && stored.Length > 0) return stored;
        var names = snap.PublicCommunities.Select(c => c.Name).ToList();
        return names.Count == 0 ? "" : $"Discover {TeamText.JoinNames(names)} and nearby South Louisiana communities.";
    }
}

/// <summary>Phrases the editors must not publish (S5 6.3). A safety net for obvious mistakes, not a reviewer.</summary>
public static class CopyRules
{
    private static readonly string[] Banned =
    [
        "safe neighborhood", "safest", "low crime", "crime rate", "good schools", "best schools", "top-rated school",
        "school rating", "school ranking", "great schools", "family-friendly", "perfect for families", "exclusive neighborhood",
        "desirable neighborhood", "does not flood", "never flooded", "no flood risk", "won't flood",
        "guaranteed", "will not flood", "flood-proof", "risk-free", "cheapest", "lowest premium", "best school", "#1",
    ];

    /// <summary>The banned phrases found in <paramref name="text"/> (case-insensitive, whole phrase).</summary>
    public static IReadOnlyList<string> Find(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        var normalized = text.Replace('’', '\'');
        return Banned.Where(p => System.Text.RegularExpressions.Regex.IsMatch(normalized, @"(?<![\p{L}\p{N}])" + System.Text.RegularExpressions.Regex.Escape(p) + @"(?![\p{L}\p{N}])", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToList();
    }
}

/// <summary>Wording for the admin Communities screens.</summary>
public static class CommunityAdmin
{
    public static string Status(Community c) =>
        c.IsPublic ? "Public"
        : !c.Page.Published ? "Hidden"
        : "Published but not shown: the name or headline is blank";

    public static string Photographs(Community c) =>
        c.HeroPhoto is not null && c.CardPhoto is not null && c.Page.CardMedia is not null && Community.PlacePhotoOk(c.Page.CardMedia) ? "hero and card"
        : c.HeroPhoto is not null ? "hero only"
        : c.CardPhoto is not null ? "card only"
        : "none: text layout";

    /// <summary>The names of public communities with no card photograph, joined for a sentence; empty when every one has one.</summary>
    public static string HomeCardsNote(SiteSnapshot snap)
    {
        var names = snap.PublicCommunities.Where(c => c.CardPhoto is null).Select(c => c.Name).ToList();
        return names.Count == 0 ? "" : TeamText.JoinNames(names);
    }

    public static string Describe(Media m) => (m.IsDecorative ? "Decorative photograph" : m.Alt) + $" ({m.Width} x {m.Height})";
}
