using System.Globalization;
using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Common;

/// <summary>The guides this build knows (S7 G-1). Each is a <c>SitePage</c> row plus content blocks; the set is fixed in code.</summary>
public static class GuideCatalog
{
    public const string KeyPrefix = "guide-";

    /// <summary>Display order (spec section 9: flood, relocation-related and waterfront guides first).</summary>
    public static readonly IReadOnlyList<string> Slugs =
        ["flood-zones-insurance", "hurricane-preparedness", "waterfront-living", "schools", "jobs", "culture-food"];

    public static string PageKey(string slug) => KeyPrefix + slug;

    public static bool IsKnown(string slug) => Slugs.Contains(slug, StringComparer.Ordinal);

    /// <summary>True for the page keys that belong to a single guide; the generic admin lists leave these out.</summary>
    public static bool IsGuideKey(string key) => key.StartsWith(KeyPrefix, StringComparison.Ordinal);
}

/// <summary>One source line. <see cref="Url"/> is empty when the address is not filled in yet.</summary>
public sealed record GuideSource(string Label, string Url);

/// <summary>One guide read from its page row and blocks.</summary>
public sealed record Guide(string Slug, string? Title, string? Summary, string? Body, string? Author, DateOnly? ReviewedOn, IReadOnlyList<GuideSource> Sources, SitePage Page)
{
    public string Path => "/guides/" + Slug;

    /// <summary>What stops this guide from being public; empty when nothing does (G-2).</summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(Title)) problems.Add("The title is blank.");
        if (string.IsNullOrWhiteSpace(Body)) problems.Add("The article text is blank.");
        if (string.IsNullOrWhiteSpace(Author)) problems.Add("The author is blank.");
        if (ReviewedOn is null) problems.Add("The reviewed date is missing or not a date.");
        else if (ReviewedOn.Value > DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1)) problems.Add("The reviewed date is in the future.");
        if (Sources.Count == 0) problems.Add("There is no source.");
        foreach (var source in Sources)
        {
            if (source.Url.Length == 0) problems.Add($"The source \"{source.Label}\" has no address.");
            else if (!SettingsValidator.IsHttpsUrl(source.Url) || !source.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                problems.Add($"The address of \"{source.Label}\" must start with https://.");
        }
        return problems;
    }

    public bool IsPublic => Page.Published && Problems().Count == 0;
}

public static class GuideText
{
    /// <summary>The /guides description when fewer than all six guides are public (S7 rule 3).</summary>
    public const string GenericIndexDescription = "Practical guides to buying, owning and living in South Louisiana from Beautiful Day Realty.";

    /// <summary>One source per line, split at the last pipe; blank lines are skipped and both parts are trimmed.</summary>
    public static IReadOnlyList<GuideSource> ParseSources(string? text)
    {
        var list = new List<GuideSource>();
        if (string.IsNullOrWhiteSpace(text)) return list;
        foreach (var raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            var bar = line.LastIndexOf('|');
            if (bar < 0) list.Add(new GuideSource(line, ""));
            else
            {
                var label = line[..bar].Trim();
                var url = line[(bar + 1)..].Trim();
                if (label.Length == 0 && url.Length == 0) continue;
                list.Add(new GuideSource(label, url));
            }
        }
        return list;
    }

    public static string WriteSources(IEnumerable<GuideSource> sources) =>
        string.Join('\n', sources.Select(s => s.Url.Length == 0 ? $"{s.Label} |" : $"{s.Label} | {s.Url}"));

    public static DateOnly? ParseReviewed(string? text) =>
        DateOnly.TryParseExact(text?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    /// <summary>"Reviewed December 2026".</summary>
    public static string ReviewedLabel(DateOnly d) => "Reviewed " + d.ToString("MMMM yyyy", CultureInfo.GetCultureInfo("en-US"));

    /// <summary>The /guides description: the stored one only when all six guides are public (S7 rule 3).</summary>
    public static string IndexDescription(SiteSnapshot snap)
    {
        var stored = snap.Page("guides")?.MetaDescription ?? "";
        return snap.PublicGuides.Count == GuideCatalog.Slugs.Count && stored.Length > 0 ? stored : GenericIndexDescription;
    }
}

/// <summary>Wording for the admin Guides screens.</summary>
public static class GuideAdmin
{
    public static string Status(Guide g)
    {
        if (g.IsPublic) return "Public";
        if (!g.Page.Published) return "Draft";
        return "Published but not shown: " + string.Join(" ", g.Problems());
    }
}
