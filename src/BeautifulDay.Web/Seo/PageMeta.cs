using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Seo;

/// <summary>Canonical URLs and the Open Graph image choice (S10 section 3.1). One implementation for the head, the sitemap, structured data and search return links.</summary>
public static class PageMeta
{
    /// <summary>The logo file, which is also the Open Graph image when the home page has no usable photograph (H-5).</summary>
    public const string LogoPath = "/images/BeautifulDayRealty_logo.webp";
    public const int LogoWidth = 2000;
    public const int LogoHeight = 990;
    public const string LogoAlt = "Beautiful Day Realty, LLC";

    /// <summary>The origin without a trailing slash, or null when none is configured.</summary>
    public static string? Origin(string? origin) =>
        string.IsNullOrWhiteSpace(origin) ? null : origin.Trim().TrimEnd('/');

    /// <summary>
    /// The canonical URL of <paramref name="path"/>: origin plus the lower-cased path with query, fragment and trailing slash removed
    /// (routes match case-insensitively, so <c>/Buy</c> canonicalizes to <c>/buy</c>). Null when no origin is configured.
    /// </summary>
    public static string? CanonicalUrl(string? origin, string? path)
    {
        var root = Origin(origin);
        if (root is null) return null;
        var clean = path ?? "";
        var cut = clean.IndexOfAny(['?', '#']);
        if (cut >= 0) clean = clean[..cut];
        clean = clean.Trim('/').ToLowerInvariant();
        return clean.Length == 0 ? root + "/" : root + "/" + clean;
    }

    /// <summary>An Open Graph image: an absolute URL, its size and (for a photograph with a description) its alt text.</summary>
    public sealed record OgImageInfo(string Url, int Width, int Height, string? Alt);

    /// <summary>The derivative of <paramref name="media"/> nearest 1200 px wide.</summary>
    public static OgImageInfo? FromMedia(string origin, Media? media)
    {
        if (media is null || media.FileName.Length == 0 || media.Width <= 0 || media.Height <= 0) return null;
        var widths = MediaWidths.For(media.Width);
        if (widths.Count == 0) return null;
        var width = widths.OrderBy(w => Math.Abs(w - 1200)).ThenBy(w => w).First();
        var alt = !media.IsDecorative && !string.IsNullOrWhiteSpace(media.Alt) ? media.Alt.Trim() : null;
        return new OgImageInfo(origin + MediaImage.Url(media.FileName, width), width, MediaWidths.HeightFor(width, media.Width, media.Height), alt);
    }

    /// <summary>The page's own photograph, else the home hero photograph (when it has a recorded source), else the logo.</summary>
    public static OgImageInfo Image(string origin, Media? own, SiteSnapshot snapshot)
    {
        if (FromMedia(origin, own) is { } mine) return mine;
        var home = snapshot.Page("home")?.HeroMedia;
        if (home is { Source: not MediaSource.Unknown } && FromMedia(origin, home) is { } hero) return hero;
        return new OgImageInfo(origin + LogoPath, LogoWidth, LogoHeight, LogoAlt);
    }
}
