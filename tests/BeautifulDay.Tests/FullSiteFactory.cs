using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

/// <summary>
/// Everything published (S10 section 9): all three agents public with synthetic portraits, all four communities and all six guides published
/// with reviewed dates and source addresses, a storm notice active and the search address set. Prepared once, on first use.
/// </summary>
public sealed class FullSiteFactory : SiteFactory
{
    private readonly SemaphoreSlim gate = new(1, 1);

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        // The sweeps send each form many times from one address; the limit itself is tested elsewhere.
        builder.UseSetting("LeadCapture:RateLimit:Permits", "10000");
    }

    private bool prepared;

    /// <summary>The storm notice, written as the admin screen would, expiring tomorrow by the real clock (the form timing rules need a running clock).</summary>
    private async Task SetStormNoticeAsync()
    {
        await using (var db = await Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync())
        {
            foreach (var (key, value) in new[]
            {
                ("notice.text", "Heavy rain is expected this week. Check road conditions before any showing."), ("notice.tone", "storm"),
                ("notice.link.url", "/contact"), ("notice.link.label", "Contact us"), ("notice.until", SiteNotice.FormatUntil(DateTime.UtcNow.AddDays(1))),
            })
            {
                var block = await db.ContentBlocks.FirstOrDefaultAsync(b => b.Key == key);
                if (block is null) db.ContentBlocks.Add(new ContentBlock { Key = key, Text = value });
                else block.Text = value;
            }
            await db.SaveChangesAsync();
        }
        Services.GetRequiredService<SiteContent>().Invalidate();
    }

    public async Task PrepareAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (prepared) return;
            await ResetAgentsAsync();
            foreach (var slug in new[] { "karly-rodrigue", "angela-fanguy", "sarah-smith" }) await MakeAgentPublicAsync(slug);
            foreach (var slug in CommunityCatalog.Slugs) await UpdatePageAsync(CommunityCatalog.PageKey(slug), p => p.Published = true);
            foreach (var slug in GuideCatalog.Slugs) await GuideTestHelpers.SetAsync(this, slug, true);
            await SetStormNoticeAsync();
            await UpdateSettingsAsync(s => s.SearchBaseUrl = "https://search.example.com");
            prepared = true;
        }
        finally
        {
            gate.Release();
        }
    }
}

public static class ThemeTestExtensions
{
    /// <summary>Stores the chosen theme exactly as the Appearance page does (the <c>site.theme</c> content block), then clears the cache. Null removes the row.</summary>
    public static async Task SetThemeAsync(this Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory, string? key)
    {
        await using (var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync())
        {
            var block = await db.ContentBlocks.FirstOrDefaultAsync(b => b.Key == "site.theme");
            if (key is null) { if (block is not null) db.ContentBlocks.Remove(block); }
            else if (block is null) db.ContentBlocks.Add(new ContentBlock { Key = "site.theme", Text = key });
            else block.Text = key;
            await db.SaveChangesAsync();
        }
        factory.Services.GetRequiredService<SiteContent>().Invalidate();
    }
}

public static class ThemeTestServices
{
    /// <summary>What a component that inherits the themed base needs when it is rendered without the site: Classic and a theme context.</summary>
    public static IServiceCollection AddClassicTheme(this IServiceCollection services) =>
        services.AddSingleton(Web.Themes.ClassicTheme.Definition).AddSingleton<Web.Themes.ThemeRegistry>().AddScoped<Web.Themes.ThemeContext>();
}
