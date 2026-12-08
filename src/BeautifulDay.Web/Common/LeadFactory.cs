using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Common;

/// <summary>What the page and the server add to the visitor's values when a lead is stored.</summary>
public sealed record LeadMeta(Guid SubmissionId, string ReferrerHost, string UtmSource, string UtmMedium, string UtmCampaign, string ConsentText, string PrivacyVersion);

/// <summary>Builds the <see cref="Lead"/> row from validated (or spam) form values (S6 section 5.3) and cleans the values that arrive outside the form fields.</summary>
public static partial class LeadFactory
{
    private static readonly JsonSerializerOptions ExtraJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [GeneratedRegex(@"[^A-Za-z0-9 _.\-]")]
    private static partial Regex UtmUnsafe();

    [GeneratedRegex(@"^[A-Za-z0-9]([A-Za-z0-9.\-]{0,198}[A-Za-z0-9])?$")]
    private static partial Regex HostName();

    [GeneratedRegex(@"\[([^\]]*)\]\([^)]*\)")]
    private static partial Regex LinkMark();

    /// <summary>A campaign value trimmed, reduced to <c>[A-Za-z0-9 _.-]</c> and cut to 100 characters.</summary>
    public static string CleanUtm(string? value)
    {
        var clean = UtmUnsafe().Replace((value ?? "").Trim(), "").Trim();
        return clean.Length > 100 ? clean[..100] : clean;
    }

    /// <summary>A referrer host name, or blank when the value is not one.</summary>
    public static string CleanHost(string? value)
    {
        var host = (value ?? "").Trim();
        return host.Length <= 200 && HostName().IsMatch(host) ? host.ToLowerInvariant() : "";
    }

    /// <summary>The host of the <c>Referer</c> header when it is an absolute http(s) address whose host differs from the request host and from the canonical host.</summary>
    public static string ReferrerHostFrom(string? referer, string requestHost, string? canonicalHost)
    {
        if (!Uri.TryCreate(referer, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return "";
        if (uri.Host.Equals(requestHost, StringComparison.OrdinalIgnoreCase)) return "";
        if (canonicalHost is not null && uri.Host.Equals(canonicalHost, StringComparison.OrdinalIgnoreCase)) return "";
        return CleanHost(uri.Host);
    }

    /// <summary>The consent line as plain text: link marks reduced to their label.</summary>
    public static string ConsentPlainText(string? block) => LinkMark().Replace((block ?? "").Replace("**", ""), "$1").Trim();

    public static string Truncate(string? value, int max)
    {
        value ??= "";
        return value.Length > max ? value[..max] : value;
    }

    public static Lead Build(LeadFormSpec spec, IReadOnlyDictionary<string, string> values, Agent? agent, LeadMeta meta, LeadStatus status, string spamReason)
    {
        string V(string id) => values.GetValueOrDefault(id, "");
        var extra = new Dictionary<string, string>();
        foreach (var field in spec.Fields.Where(f => !f.Core))
        {
            var value = V(field.Id);
            if (value.Length > 0) extra[field.Id] = Truncate(value, field.MaxLength);
        }
        return new Lead
        {
            SubmissionId = meta.SubmissionId,
            Kind = spec.Kind,
            Status = status,
            SpamReason = Truncate(spamReason, 20),
            AgentId = agent?.Id,
            Interest = Enum.TryParse<LeadInterest>(V("Interest"), out var interest) && interest != LeadInterest.None && Enum.IsDefined(interest) ? interest : LeadInterest.None,
            Name = Truncate(V("Name"), 200),
            Email = Truncate(V("Email"), 200),
            Phone = Truncate(V("Phone"), 50),
            PreferredContact = Enum.TryParse<PreferredContact>(V("PreferredContact"), out var contact) && contact != PreferredContact.None && Enum.IsDefined(contact) ? contact : PreferredContact.None,
            Message = Truncate(V("Message"), 4000),
            Extra = extra.Count == 0 ? "" : JsonSerializer.Serialize(extra, ExtraJson),
            SourcePath = spec.Path,
            ReferrerHost = CleanHost(meta.ReferrerHost),
            UtmSource = CleanUtm(meta.UtmSource), UtmMedium = CleanUtm(meta.UtmMedium), UtmCampaign = CleanUtm(meta.UtmCampaign),
            ConsentText = Truncate(meta.ConsentText, 1000),
            PrivacyVersion = Truncate(meta.PrivacyVersion, 50),
        };
    }
}
