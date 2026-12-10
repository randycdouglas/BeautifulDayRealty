using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BeautifulDay.Web.Common.Email;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Web.Common;

/// <summary>
/// <c>POST /internal/leads/listing</c>: the search site hands a listing inquiry to the same inbox the public forms feed
/// (docs/contracts/LEAD_INTAKE_CONTRACT.md). Inert until <c>Leads:IntakeToken</c> is set: without a valid token every request is a 404.
/// </summary>
public static class LeadIntake
{
    public const string TokenKey = "Leads:IntakeToken";
    public const int MinTokenLength = 32;
    public const int MaxBody = 16 * 1024;
    public const string QuestionLabel = "Question about the property";
    public const string ShowingLabel = "Showing request";

    private static readonly string[] SpamReasons = ["honeypot", "fast", "token"];
    private static readonly LeadField ConsentField = new("ConsentText", "Consent", LeadFieldType.Text, MaxLength: 1000);

    /// <summary>True when a token of at least 32 characters is configured.</summary>
    public static bool IsConfigured(IConfiguration config) => (config[TokenKey] ?? "").Length >= MinTokenLength;

    /// <summary>The host a listing page link must point at: the search address in settings, else <c>Search:ApiBaseUrl</c>. Null when neither is usable.</summary>
    public static string? SearchHost(SiteSnapshot snap, IConfiguration config)
    {
        var raw = snap.Settings.SearchBaseUrl.Trim();
        if (raw.Length == 0) raw = (config["Search:ApiBaseUrl"] ?? "").Trim();
        return Uri.TryCreate(raw, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? uri.Host : null;
    }

    /// <summary>True for an absolute https address with no user info whose host is the search host.</summary>
    public static bool IsSearchLink(string? value, string? searchHost) =>
        searchHost is not null && Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
        && uri.UserInfo.Length == 0 && string.Equals(uri.Host, searchHost, StringComparison.OrdinalIgnoreCase);

    public static void MapLeadIntake(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/internal/leads/listing", HandleAsync);

    private static async Task<IResult> HandleAsync(HttpContext context, IConfiguration config, LeadSchema schema, SiteContent content,
        IDbContextFactory<SiteDbContext> factory, MailSettings mail, OutboxDrainer drainer, TimeProvider time, ILogger<LeadSchema> log)
    {
        var token = config[TokenKey] ?? "";
        var supplied = context.Request.Headers[SiteEndpoints.InternalTokenHeader].ToString();
        if (token.Length < MinTokenLength || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied), Encoding.UTF8.GetBytes(token)))
        {
            // A bare 404: the status-code page would re-execute this POST as a page and answer 400 (antiforgery).
            context.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodePagesFeature>()?.Enabled = false;
            return Results.NotFound();
        }
        context.Response.Headers.CacheControl = "no-store";
        var ct = context.RequestAborted;
        if (!await schema.IsReadyAsync(ct)) return Results.Json(new { error = "Lead capture is not ready." }, statusCode: StatusCodes.Status503ServiceUnavailable);

        var body = await ReadBodyAsync(context.Request, ct);
        if (body is null) return Bad("The request is too large.");
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            return Bad("The request is not valid JSON.");
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return Bad("The request must be a JSON object.");
            if (!root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var v) || v != 1)
            {
                return Bad("Unsupported version.");
            }
            if (!Guid.TryParse(Text(root, "submissionId"), out var submissionId) || submissionId == Guid.Empty) return Bad("submissionId must be a GUID.");

            var request = Text(root, "request");
            string requestLabel;
            if (request.Equals("question", StringComparison.OrdinalIgnoreCase)) requestLabel = QuestionLabel;
            else if (request.Equals("showing", StringComparison.OrdinalIgnoreCase)) requestLabel = ShowingLabel;
            else return Bad("request must be question or showing.");

            var snap = await content.GetAsync();
            var spec = LeadForms.For(LeadKind.Listing);
            var listing = root.TryGetProperty("listing", out var l) && l.ValueKind == JsonValueKind.Object ? l : default;
            string Clean(string id, JsonElement from, string property)
            {
                var field = spec.Field(id)!;
                return LeadFactory.Truncate(LeadValidator.NormalizeValue(field, from.ValueKind == JsonValueKind.Object ? Text(from, property) : ""), field.MaxLength);
            }

            var values = new Dictionary<string, string>
            {
                ["Name"] = Clean("Name", root, "name"),
                ["Email"] = Clean("Email", root, "email"),
                ["Phone"] = Clean("Phone", root, "phone"),
                ["Message"] = Clean("Message", root, "message"),
                ["Request"] = requestLabel,
                ["PreferredTime"] = Clean("PreferredTime", root, "preferredTime"),
                ["ListingAddress"] = Clean("ListingAddress", listing, "address"),
                ["ListingNumber"] = Clean("ListingNumber", listing, "mlsNumber"),
                ["ListingPrice"] = Clean("ListingPrice", listing, "price"),
                ["ListingStatus"] = Clean("ListingStatus", listing, "status"),
            };
            var url = LeadValidator.NormalizeValue(spec.Field("ListingUrl")!, listing.ValueKind == JsonValueKind.Object ? Text(listing, "url") : "");
            var referrerHost = "";
            values["ListingUrl"] = "";
            if (url.Length > 0 && url.Length <= spec.Field("ListingUrl")!.MaxLength && IsSearchLink(url, SearchHost(snap, config)))
            {
                values["ListingUrl"] = url;
                referrerHost = LeadFactory.CleanHost(new Uri(url).Host);
            }
            var rental = listing.ValueKind == JsonValueKind.Object && listing.TryGetProperty("rental", out var r) && r.ValueKind == JsonValueKind.True;
            if (!rental) values["Interest"] = nameof(LeadInterest.Buy);

            var spamReason = Text(root, "spamReason").Trim().ToLowerInvariant();
            var isSpam = SpamReasons.Contains(spamReason);
            if (!isSpam)
            {
                var errors = LeadValidator.Validate(spec, values, snap);
                if (errors.Count > 0) return Bad(errors.First().Value);
            }

            var consent = LeadFactory.Truncate(LeadValidator.NormalizeValue(ConsentField, Text(root, "consentText")), 1000);
            var meta = new LeadMeta(submissionId, referrerHost, "", "", "", consent, snap.Settings.PrivacyVersion);
            var now = time.GetUtcNow().UtcDateTime;

            try
            {
                await using var db = await factory.CreateDbContextAsync(ct);
                var existing = await db.Leads.Where(x => x.SubmissionId == submissionId).Select(x => (int?)x.Id).FirstOrDefaultAsync(ct);
                if (existing is not null) return Stored(existing.Value, duplicate: true);

                var lead = LeadFactory.Build(spec, values, null, meta, isSpam ? LeadStatus.Spam : LeadStatus.New, isSpam ? spamReason : "");
                lead.SourcePath = LeadFactory.Truncate("search: /listing/" + values["ListingNumber"], 200);
                foreach (var row in LeadMail.Plan(lead, null, snap, mail.IsConfigured, now, includeAck: true)) lead.Outbox.Add(row);
                db.Leads.Add(lead);
                try
                {
                    await db.SaveChangesAsync(ct);
                }
                catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
                {
                    await using var again = await factory.CreateDbContextAsync(ct);
                    var id = await again.Leads.Where(x => x.SubmissionId == submissionId).Select(x => (int?)x.Id).FirstOrDefaultAsync(ct);
                    return id is null ? Results.Json(new { error = "Try again." }, statusCode: StatusCodes.Status503ServiceUnavailable) : Stored(id.Value, duplicate: true);
                }
                log.LogInformation("Inquiry {Id} stored: {Kind}, {Status}.", lead.Id, lead.Kind, lead.Status);
                drainer.Signal();
                return Stored(lead.Id, duplicate: false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError("A listing inquiry could not be stored: {Type}.", ex.GetType().Name);
                return Results.Json(new { error = "Could not store the inquiry." }, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        }
    }

    private static IResult Stored(int id, bool duplicate) => Results.Json(new { id, duplicate });

    private static IResult Bad(string message) => Results.Json(new { error = message }, statusCode: StatusCodes.Status400BadRequest);

    private static string Text(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    /// <summary>The body bytes, or null when it is longer than 16 KB.</summary>
    private static async Task<byte[]?> ReadBodyAsync(HttpRequest request, CancellationToken ct)
    {
        if (request.ContentLength > MaxBody) return null;
        var buffer = new byte[MaxBody + 1];
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await request.Body.ReadAsync(buffer.AsMemory(total, buffer.Length - total), ct);
            if (read == 0) break;
            total += read;
        }
        return total > MaxBody ? null : buffer[..total];
    }
}
