using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Web.Themes;

public enum SearchSyncKind { Synced, NotConfigured, DidNotAnswer, Rejected }

public sealed record SearchSyncOutcome(SearchSyncKind Kind, string? Message = null);

/// <summary>
/// Keeps the listing search on the same look as this site (S17). The saved Appearance choice is the source of truth; the search site's
/// last confirmed theme is stored as an admin-only content block. Never throws and never blocks a save.
/// </summary>
public sealed class SearchAppearanceSync(
    SearchAppearanceClient client, ThemeRegistry registry, SiteContent content, IDbContextFactory<SiteDbContext> factory)
{
    public const string RejectedMessage = "The listing search does not have this look yet. Tell your web developer.";

    private readonly SemaphoreSlim gate = new(1, 1);

    public bool IsConfigured => client.IsConfigured;

    public string ActiveKey(SiteSnapshot snap) => registry.Resolve(ThemeSettings.Stored(snap)).Key;

    /// <summary>The active look differs from what the search site last confirmed (nothing confirmed means Classic).</summary>
    public bool IsPending(SiteSnapshot snap)
    {
        var ack = ThemeSettings.SearchAck(snap);
        return ActiveKey(snap) != (string.IsNullOrWhiteSpace(ack) ? ThemeRegistry.DefaultKey : ack.Trim());
    }

    public async Task<SearchSyncOutcome> PushAsync(CancellationToken ct = default)
    {
        if (!client.IsConfigured) return new SearchSyncOutcome(SearchSyncKind.NotConfigured);
        try
        {
            await gate.WaitAsync(ct);
            try
            {
                var key = ActiveKey(await content.GetAsync(ct));
                var result = await client.SetAsync(key, ct);
                if (result.Theme is not null)
                {
                    await ThemeSettings.SaveSearchAckAsync(factory, content, key);
                    return new SearchSyncOutcome(SearchSyncKind.Synced);
                }
                return result.Rejected
                    ? new SearchSyncOutcome(SearchSyncKind.Rejected, RejectedMessage)
                    : new SearchSyncOutcome(SearchSyncKind.DidNotAnswer, SearchAppearanceClient.DidNotAnswer);
            }
            finally { gate.Release(); }
        }
        catch (Exception)
        {
            return new SearchSyncOutcome(SearchSyncKind.DidNotAnswer, SearchAppearanceClient.DidNotAnswer);
        }
    }

    /// <summary>Saves-time push: at most 4 seconds, outcome ignored by the caller.</summary>
    public async Task PushAfterSaveAsync()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        await PushAsync(cts.Token);
    }

    /// <summary>One worker pass: pushes only when configured and pending.</summary>
    public async Task<SearchSyncOutcome?> RetryIfPendingAsync(CancellationToken ct = default)
    {
        if (!client.IsConfigured) return null;
        try
        {
            if (!IsPending(await content.GetAsync(ct))) return null;
        }
        catch (Exception) { return null; }
        return await PushAsync(ct);
    }
}
