using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Web.Common;

/// <summary>
/// Lead capture needs the AddLeads migration. Until the owner imports schema.sql the tables do not exist;
/// everything that touches Leads or OutboxEmails asks this first (S6 L-1).
/// </summary>
public sealed class LeadSchema(IDbContextFactory<SiteDbContext> factory, TimeProvider time)
{
    public const string MigrationSuffix = "_AddLeads";
    public static readonly TimeSpan RecheckEvery = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim gate = new(1, 1);
    private volatile bool ready;
    private DateTimeOffset lastCheck = DateTimeOffset.MinValue;

    /// <summary>True once the AddLeads migration is applied. A true answer lasts for the life of the process; a false one is re-checked at most every 30 seconds.</summary>
    public async ValueTask<bool> IsReadyAsync(CancellationToken ct = default)
    {
        if (ready) return true;
        var now = time.GetUtcNow();
        if (lastCheck != DateTimeOffset.MinValue && now - lastCheck < RecheckEvery) return false;

        await gate.WaitAsync(ct);
        try
        {
            if (ready) return true;
            now = time.GetUtcNow();
            if (lastCheck != DateTimeOffset.MinValue && now - lastCheck < RecheckEvery) return false;
            try
            {
                await using var db = await factory.CreateDbContextAsync(ct);
                ready = !(await db.Database.GetPendingMigrationsAsync(ct)).Any(m => m.EndsWith(MigrationSuffix, StringComparison.Ordinal));
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                ready = false;
            }
            lastCheck = now;
            return ready;
        }
        finally
        {
            gate.Release();
        }
    }
}
