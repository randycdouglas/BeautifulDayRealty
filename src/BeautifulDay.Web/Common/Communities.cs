using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Common;

/// <summary>The communities this build knows (S5 C-3). Each is a <c>SitePage</c> row plus content blocks; the set is fixed in code.</summary>
public static class CommunityCatalog
{
    /// <summary>The communities in display order. Slugs are the spec's and never change.</summary>
    public static readonly IReadOnlyList<string> Slugs = ["houma", "bayou-cane", "thibodaux", "west-end"];

    /// <summary>The two communities shown as photo tiles on the home page (V3).</summary>
    public static readonly IReadOnlyList<string> HomeFeatured = ["houma", "thibodaux"];

    public const string KeyPrefix = "community-";

    public static string PageKey(string slug) => KeyPrefix + slug;

    public static bool IsKnown(string slug) => Slugs.Contains(slug, StringComparer.Ordinal);

    /// <summary>True for the page keys that belong to a community; the generic admin lists leave these out.</summary>
    public static bool IsCommunityKey(string key) => key.StartsWith(KeyPrefix, StringComparison.Ordinal);
}

/// <summary>One community read from its page row and blocks.</summary>
public sealed record Community(string Slug, string Name, string? Headline, string? HeroLine, string? Body, SitePage Page)
{
    public string Path => "/communities/" + Slug;

    /// <summary>The community's stored search query in canonical form (S8), or null when blank or invalid.</summary>
    public string? SearchQuery { get; init; }

    /// <summary>The one rule every reader uses.</summary>
    public bool IsPublic => Page.Published && Name.Length > 0 && !string.IsNullOrWhiteSpace(Headline);

    public Media? CardPhoto => PlacePhotoOk(Page.CardMedia) ? Page.CardMedia : PlacePhotoOk(Page.HeroMedia) ? Page.HeroMedia : null;

    public Media? HeroPhoto => PlacePhotoOk(Page.HeroMedia) ? Page.HeroMedia : null;

    /// <summary>A photograph may stand for a place only with a recorded source and a description (or marked decorative).</summary>
    public static bool PlacePhotoOk(Media? m) => m is not null && m.Source != MediaSource.Unknown && (m.IsDecorative || !string.IsNullOrWhiteSpace(m.Alt));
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

    public static string Describe(Media m) => (m.IsDecorative ? "Decorative photograph" : m.Alt) + $" ({m.Width} x {m.Height})";
}
