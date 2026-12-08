using System.Globalization;

namespace BeautifulDay.Web.Common;

/// <summary>Times are stored in UTC and shown in the brokerage's time zone, America/Chicago.</summary>
public sealed class SiteTime(TimeProvider time)
{
    public static readonly TimeZoneInfo Zone = Find();

    private static TimeZoneInfo Find()
    {
        foreach (var id in new[] { "America/Chicago", "Central Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch (TimeZoneNotFoundException) { } catch (InvalidTimeZoneException) { }
        }
        return TimeZoneInfo.Utc;
    }

    public DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    public static DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);

    /// <summary>For example "December 8, 2026 3:42 PM Central".</summary>
    public static string Long(DateTime utc, TimeZoneInfo? zone = null) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone ?? Zone).ToString("MMMM d, yyyy h:mm tt", CultureInfo.InvariantCulture) + " Central";

    /// <summary>For example "Dec 8, 2026 3:42 PM".</summary>
    public static string Short(DateTime utc) => ToLocal(utc).ToString("MMM d, yyyy h:mm tt", CultureInfo.InvariantCulture);

    /// <summary>Sortable form for exports.</summary>
    public static string Sortable(DateTime utc) => ToLocal(utc).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
