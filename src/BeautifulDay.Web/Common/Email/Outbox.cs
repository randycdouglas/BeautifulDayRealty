using System.Security.Cryptography;
using System.Text;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Web.Common.Email;

public static class OutboxBackoff
{
    public const int MaxAttempts = 8;

    private static readonly TimeSpan[] Steps =
    [
        TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromHours(1),
        TimeSpan.FromHours(3), TimeSpan.FromHours(6), TimeSpan.FromHours(12), TimeSpan.FromHours(24),
    ];

    /// <summary>The wait before the next attempt after <paramref name="attemptsMade"/> failed attempts, or null when attempts are exhausted (the row fails).</summary>
    public static TimeSpan? After(int attemptsMade) => attemptsMade >= MaxAttempts ? null : Steps[Math.Max(attemptsMade, 1) - 1];
}

public sealed record DrainResult(int Sent, int Failed, int Remaining);

/// <summary>Sends due outbox rows (S6 section 6.3). Never creates, changes or duplicates a lead.</summary>
public sealed class OutboxDrainer(
    IDbContextFactory<SiteDbContext> factory, LeadSchema schema, MailSettings mail, IEmailSender sender,
    SiteContent content, IConfiguration config, TimeProvider time, ILogger<OutboxDrainer> logger)
{
    public static readonly TimeSpan Lease = TimeSpan.FromMinutes(10);

    private readonly SemaphoreSlim signal = new(0, int.MaxValue);

    /// <summary>Wakes the worker (a lead was just saved).</summary>
    public void Signal() => signal.Release();

    public Task<bool> WaitAsync(TimeSpan timeout, CancellationToken ct) => signal.WaitAsync(timeout, ct);

    public async Task<DrainResult> DrainAsync(int max = 10, CancellationToken ct = default)
    {
        if (!await schema.IsReadyAsync(ct) || !mail.IsConfigured) return new DrainResult(0, 0, 0);

        var now = time.GetUtcNow().UtcDateTime;
        await using var db = await factory.CreateDbContextAsync(ct);
        var due = await db.OutboxEmails.AsNoTracking()
            .Where(o => o.SentUtc == null && o.FailedUtc == null && o.NextAttemptUtc <= now)
            .OrderBy(o => o.NextAttemptUtc).ThenBy(o => o.Id).Take(max)
            .Select(o => new { o.Id, o.NextAttemptUtc }).ToListAsync(ct);

        int sent = 0, failed = 0;
        var zone = SiteTime.Zone;
        foreach (var item in due)
        {
            // Lease: another instance that read the same row loses this update and skips it.
            var leaseUntil = now + Lease;
            var leased = await db.OutboxEmails
                .Where(o => o.Id == item.Id && o.NextAttemptUtc == item.NextAttemptUtc && o.SentUtc == null && o.FailedUtc == null)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.NextAttemptUtc, leaseUntil).SetProperty(o => o.Attempts, o => o.Attempts + 1), ct);
            if (leased == 0) continue;

            var row = await db.OutboxEmails.AsTracking().Include(o => o.Lead).ThenInclude(l => l!.Agent).FirstOrDefaultAsync(o => o.Id == item.Id, ct);
            if (row?.Lead is null) continue;
            try
            {
                if (row.Lead.Status == LeadStatus.Spam)
                {
                    row.FailedUtc = now;
                    row.LastError = "Skipped: the inquiry is marked as spam.";
                    failed++;
                }
                else
                {
                    var snap = await content.GetAsync(ct);
                    var to = row.To.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    var message = LeadMail.Compose(row.Purpose, row.Lead, row.Lead.Agent, snap, config, zone, to);
                    await sender.SendAsync(message, ct);
                    row.SentUtc = time.GetUtcNow().UtcDateTime;
                    row.LastError = "";
                    sent++;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                failed++;
                row.LastError = Describe(ex);
                var wait = OutboxBackoff.After(row.Attempts);
                var at = time.GetUtcNow().UtcDateTime;
                if (wait is null) row.FailedUtc = at;
                else row.NextAttemptUtc = at + wait.Value;
                logger.LogWarning("Outbox row {Id} (attempt {Attempts}) failed: {Type}.", row.Id, row.Attempts, ex.GetType().Name);
            }
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
        }

        var remaining = await db.OutboxEmails.CountAsync(o => o.SentUtc == null && o.FailedUtc == null && o.NextAttemptUtc <= now, ct);
        return new DrainResult(sent, failed, remaining);
    }

    /// <summary>The exception type and the first 300 characters of its message; never a credential.</summary>
    public static string Describe(Exception ex)
    {
        var message = string.Concat(ex.Message.Select(c => char.IsControl(c) ? ' ' : c));
        if (message.Length > 300) message = message[..300];
        return $"{ex.GetType().Name}: {message}";
    }
}

/// <summary>Runs <see cref="OutboxDrainer"/> when signalled or every 60 seconds, and once a day removes old spam and sent mail rows (S6 section 6.3).</summary>
public sealed class OutboxWorker(OutboxDrainer drainer, IDbContextFactory<SiteDbContext> factory, LeadSchema schema, IConfiguration config, TimeProvider time, ILogger<OutboxWorker> logger) : BackgroundService
{
    private DateTime lastCleanup = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue("LeadCapture:Worker:Enabled", true)) return;
        // Let the app finish starting before the first cycle.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await drainer.WaitAsync(TimeSpan.FromSeconds(60), stoppingToken);
                DrainResult result;
                do
                {
                    result = await drainer.DrainAsync(10, stoppingToken);
                }
                while (result.Sent + result.Failed > 0 && !stoppingToken.IsCancellationRequested);
                await CleanupAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError("Outbox cycle failed: {Type}.", ex.GetType().Name);
            }
        }
    }

    private async Task CleanupAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        if (lastCleanup != DateTime.MinValue && now - lastCleanup < TimeSpan.FromHours(24)) return;
        if (!await schema.IsReadyAsync(ct)) return;
        await using var db = await factory.CreateDbContextAsync(ct);
        var spam = await db.Leads.Where(l => l.Status == LeadStatus.Spam && l.CreatedUtc < now.AddDays(-30)).ExecuteDeleteAsync(ct);
        var sent = await db.OutboxEmails.Where(o => o.SentUtc != null && o.SentUtc < now.AddDays(-90)).ExecuteDeleteAsync(ct);
        lastCleanup = now;
        if (spam + sent > 0) logger.LogInformation("Cleanup removed {Spam} spam inquiries and {Sent} sent mail rows.", spam, sent);
    }
}

public static class OutboxEndpoints
{
    /// <summary><c>POST /internal/run/outbox</c>: drains up to 50 due rows. Same token check as <c>/internal/diag</c>.</summary>
    public static void MapOutboxJob(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/internal/run/outbox", async (HttpContext context, IConfiguration config, LeadSchema schema, MailSettings mail, OutboxDrainer drainer) =>
        {
            var token = config["Internal:JobToken"] ?? "";
            var supplied = context.Request.Headers[SiteEndpoints.InternalTokenHeader].ToString();
            if (token.Length < 32 || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied), Encoding.UTF8.GetBytes(token)))
            {
                return Results.NotFound();
            }
            context.Response.Headers.CacheControl = "no-store";
            if (!await schema.IsReadyAsync(context.RequestAborted)) return Results.Text("lead capture is off", "text/plain", Encoding.UTF8);
            if (!mail.IsConfigured) return Results.Text("mail is not configured", "text/plain", Encoding.UTF8);
            var result = await drainer.DrainAsync(50, context.RequestAborted);
            return Results.Text($"sent: {result.Sent}, failed: {result.Failed}, remaining: {result.Remaining}", "text/plain", Encoding.UTF8);
        });
}
