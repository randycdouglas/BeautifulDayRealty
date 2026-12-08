namespace BeautifulDay.Web.Common;

public enum GuardVerdict { Accept, Spam, Expired }

/// <summary>The spam and timing rules for a form post (S6 section 5.2). Pure.</summary>
public static class LeadGuard
{
    public static readonly TimeSpan MinimumFillTime = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan MaximumAge = TimeSpan.FromHours(2);

    /// <summary>First match wins: unreadable or foreign token, filled honeypot, too fast (spam); too old (expired); otherwise accept.</summary>
    public static (GuardVerdict Verdict, string Reason) Check(bool tokenValid, string tokenSlug, string formSlug, DateTime renderedUtc, DateTime nowUtc, string honeypot)
    {
        if (!tokenValid || !string.Equals(tokenSlug, formSlug, StringComparison.Ordinal)) return (GuardVerdict.Spam, "token");
        if (!string.IsNullOrWhiteSpace(honeypot)) return (GuardVerdict.Spam, "honeypot");
        var age = nowUtc - renderedUtc;
        if (age < MinimumFillTime) return (GuardVerdict.Spam, "fast");
        if (age > MaximumAge) return (GuardVerdict.Expired, "");
        return (GuardVerdict.Accept, "");
    }
}
