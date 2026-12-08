using System.Globalization;
using Microsoft.AspNetCore.DataProtection;

namespace BeautifulDay.Web.Common;

/// <summary>
/// The signed token written into every rendered lead form (S6 section 5.1): which form, when it was rendered and the submission id.
/// Protected with the persisted data-protection keys, so it survives a restart and a redeploy.
/// </summary>
public sealed class LeadFormToken(IDataProtectionProvider provider)
{
    private readonly IDataProtector protector = provider.CreateProtector("BeautifulDay.LeadForm.v1");

    public string Create(string slug, DateTime renderedUtc, Guid? submissionId = null) =>
        protector.Protect($"{slug}|{renderedUtc.Ticks.ToString(CultureInfo.InvariantCulture)}|{(submissionId ?? Guid.NewGuid()):N}");

    public bool TryRead(string? token, out string slug, out DateTime renderedUtc, out Guid submissionId)
    {
        slug = ""; renderedUtc = default; submissionId = default;
        if (string.IsNullOrWhiteSpace(token) || token.Length > 1000) return false;
        try
        {
            var parts = protector.Unprotect(token.Trim()).Split('|');
            if (parts.Length != 3
                || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
                || ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks
                || !Guid.TryParseExact(parts[2], "N", out var id)) return false;
            slug = parts[0]; renderedUtc = new DateTime(ticks, DateTimeKind.Utc); submissionId = id;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
