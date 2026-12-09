using System.Globalization;
using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Common;

/// <summary>
/// The optional notice bar (S9): five content blocks, no table. Activity is decided at render time from the clock, never from the cache.
/// </summary>
public sealed record SiteNotice(string Text, string? LinkUrl, string? LinkLabel, bool Storm, DateTime UntilUtc)
{
    public const string TextKey = "notice.text", LinkUrlKey = "notice.link.url", LinkLabelKey = "notice.link.label", ToneKey = "notice.tone", UntilKey = "notice.until";
    public const string StormTextKey = "notice.storm.text", StormLinkKey = "notice.storm.link";
    public const int MaxText = 240, MaxLinkUrl = 300, MaxLinkLabel = 80, MaxDaysAhead = 60;

    /// <summary>The blocks only the Notice screen edits; the generic Content screen leaves them out (the two storm texts stay editable there).</summary>
    public static readonly IReadOnlyList<string> AdminKeys = [TextKey, LinkUrlKey, LinkLabelKey, ToneKey, UntilKey];

    public static bool IsAdminOnlyKey(string key) => AdminKeys.Contains(key, StringComparer.Ordinal);

    public bool HasLink => LinkUrl is not null && LinkLabel is not null;
    public bool LinkIsExternal => LinkUrl is not null && LinkUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    /// <summary>The stored notice, or null when the text is blank or the expiry is missing or unreadable. Does not look at the clock.</summary>
    public static SiteNotice? Read(SiteSnapshot snap)
    {
        var text = snap.Block(TextKey);
        if (text is null || ParseUntil(snap.Block(UntilKey)) is not { } until) return null;
        var url = snap.Block(LinkUrlKey);
        var label = snap.Block(LinkLabelKey);
        var link = url is not null && label is not null && IsAllowedLink(url);
        var storm = string.Equals(snap.Block(ToneKey), "storm", StringComparison.OrdinalIgnoreCase);
        return new SiteNotice(text, link ? url : null, link ? label : null, storm, until);
    }

    public bool IsActive(DateTime nowUtc) => UntilUtc > nowUtc;

    /// <summary>The stored expiry as a UTC instant, or null when blank or unreadable.</summary>
    public static DateTime? ParseUntil(string? stored) =>
        stored is not null && DateTime.TryParse(stored, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc) ? utc : null;

    /// <summary>The stored form, for example 2026-12-31T05:59:00Z.</summary>
    public static string FormatUntil(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    /// <summary>"/path" (not "//", no backslash, no spaces or control characters) or an https URL.</summary>
    public static bool IsAllowedLink(string url)
    {
        if (url.Length == 0 || url.Length > MaxLinkUrl || url.Any(c => char.IsControl(c) || char.IsWhiteSpace(c))) return false;
        if (url[0] == '/') return !url.StartsWith("//", StringComparison.Ordinal) && !url.Contains('\\');
        return SettingsValidator.IsHttpsUrl(url);
    }
}

/// <summary>The one-sentence status the Notice screen and the dashboard show.</summary>
public static class SiteNoticeStatus
{
    public static string Describe(SiteNotice? notice, DateTime nowUtc) =>
        notice is null ? "No notice is showing."
        : notice.IsActive(nowUtc) ? $"A notice is showing now, until {When(notice.UntilUtc)} Central."
        : $"A notice is saved but it expired on {When(notice.UntilUtc)} Central.";

    private static string When(DateTime utc) => SiteTime.ToLocal(utc).ToString("dddd, MMMM d, yyyy 'at' h:mm tt", System.Globalization.CultureInfo.InvariantCulture);
}
