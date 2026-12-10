namespace BeautifulDay.Web.Themes;

/// <summary>Retries the search-appearance push until the search site has confirmed the active look (S17). First pass 20 seconds after start; <c>Search:AppearanceRetrySeconds</c> (default 300, 0 disables).</summary>
public sealed class SearchAppearanceWorker(SearchAppearanceSync sync, IConfiguration config, ILogger<SearchAppearanceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var seconds = config.GetValue("Search:AppearanceRetrySeconds", 300);
        if (seconds <= 0) return;
        var delay = TimeSpan.FromSeconds(20);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(delay, stoppingToken);
                await sync.RetryIfPendingAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError("Search appearance pass failed: {Type}.", ex.GetType().Name);
            }
            delay = TimeSpan.FromSeconds(seconds);
        }
    }
}
