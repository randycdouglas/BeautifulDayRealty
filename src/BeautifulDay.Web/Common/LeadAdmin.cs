using System.Text;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Web.Common;

/// <summary>Filters, labels and the CSV export of the admin inquiries inbox (S6 section 7).</summary>
public static class LeadAdmin
{
    public const int PageSize = 50;
    public const int ExportCap = 5000;

    public static readonly IReadOnlyList<(string Value, string Label)> StatusFilters =
    [
        ("open", "Open (new and contacted)"), ("New", "New"), ("Contacted", "Contacted"), ("Closed", "Closed"), ("Spam", "Spam"), ("all", "All"),
    ];

    /// <summary>Applies the <c>status</c> and <c>kind</c> filters. An unknown status means <c>open</c>; an unknown kind means every kind.</summary>
    public static IQueryable<Lead> Filter(IQueryable<Lead> leads, string? status, string? kind)
    {
        status = NormalizeStatus(status);
        if (status == "open") leads = leads.Where(l => l.Status == LeadStatus.New || l.Status == LeadStatus.Contacted);
        else if (status != "all")
        {
            var wanted = Enum.Parse<LeadStatus>(status);
            leads = leads.Where(l => l.Status == wanted);
        }
        if (Enum.TryParse<LeadKind>(kind, out var k) && Enum.IsDefined(k)) leads = leads.Where(l => l.Kind == k);
        return leads;
    }

    public static string NormalizeStatus(string? status) =>
        StatusFilters.Any(f => f.Value == status) ? status! : "open";

    public static string StatusLabel(string status) => StatusFilters.First(f => f.Value == NormalizeStatus(status)).Label;

    public static string SpamReasonText(string reason) => reason switch
    {
        "honeypot" => "The hidden anti-spam field was filled.",
        "fast" => "Sent less than 3 seconds after the page loaded.",
        "token" => "The form's security token was missing or invalid.",
        _ => "Marked as spam.",
    };

    public static string Query(string status, string? kind) =>
        "?status=" + Uri.EscapeDataString(NormalizeStatus(status)) + (Enum.TryParse<LeadKind>(kind, out var k) && Enum.IsDefined(k) ? "&kind=" + k : "");

    /// <summary>The CSV text (without the byte order mark) for the filtered inquiries.</summary>
    public static async Task<string> ExportAsync(SiteDbContext db, string? status, string? kind)
    {
        var rows = await Filter(db.Leads.AsNoTracking(), status, kind).OrderByDescending(l => l.CreatedUtc).ThenByDescending(l => l.Id).Take(ExportCap)
            .Select(l => new { Lead = l, Agent = l.Agent == null ? "" : l.Agent.Name }).ToListAsync();
        string[] header = ["Id", "Received (Central)", "Type", "Status", "Name", "Email", "Phone", "Preferred contact", "Interested in", "Team member", "Message", "Details",
            "Source page", "Referrer", "UTM source", "UTM medium", "UTM campaign", "Notes"];
        return Csv.Table(header, rows.Select(r => (IEnumerable<string?>)
        [
            r.Lead.Id.ToString(), SiteTime.Sortable(r.Lead.CreatedUtc), LeadForms.KindLabel(r.Lead.Kind), r.Lead.Status.ToString(), r.Lead.Name, r.Lead.Email, r.Lead.Phone,
            LeadForms.PreferredContactLabel(r.Lead.PreferredContact), LeadForms.InterestLabel(r.Lead.Interest), r.Agent, r.Lead.Message,
            string.Join("; ", LeadForms.ExtraEntries(r.Lead).Select(e => $"{e.Label}: {e.Value}")),
            r.Lead.SourcePath, r.Lead.ReferrerHost, r.Lead.UtmSource, r.Lead.UtmMedium, r.Lead.UtmCampaign, r.Lead.Notes,
        ]));
    }

    /// <summary><c>GET /admin/leads/export.csv</c> (signed-in admins only; the admin-host rule and no-store already apply to the path).</summary>
    public static void MapLeadExport(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/admin/leads/export.csv", async (HttpContext context, IDbContextFactory<SiteDbContext> factory, LeadSchema schema, TimeProvider time, string? status, string? kind) =>
        {
            if (!await schema.IsReadyAsync(context.RequestAborted))
            {
                return Results.Text("Lead capture is off until the database update is imported.", "text/plain", Encoding.UTF8, StatusCodes.Status503ServiceUnavailable);
            }
            await using var db = await factory.CreateDbContextAsync(context.RequestAborted);
            var csv = await ExportAsync(db, status, kind);
            var utf8 = new UTF8Encoding(true);
            var bytes = utf8.GetPreamble().Concat(utf8.GetBytes(csv)).ToArray();
            var date = SiteTime.ToLocal(time.GetUtcNow().UtcDateTime).ToString("yyyyMMdd");
            return Results.File(bytes, "text/csv; charset=utf-8", $"inquiries-{date}.csv");
        }).RequireAuthorization(p => p.RequireRole(AdminDefaults.Role));
}
