using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BeautifulDay.Tests;

/// <summary>Boots the site against a throwaway LocalDB database that is dropped when the fixture is disposed.</summary>
public class SiteFactory : WebApplicationFactory<Program>
{
    private readonly string dbName = "BeautifulDayTest_" + Guid.NewGuid().ToString("N");

    protected virtual bool EverythingLive => false;
    protected virtual bool ShowDrafts => false;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default",
            $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true");
        if (ShowDrafts) builder.UseSetting("Content:ShowDrafts", "true");
        if (EverythingLive)
        {
            builder.ConfigureServices(s => s.Replace(ServiceDescriptor.Singleton<ILiveRoutes, AllLiveRoutes>()));
        }
    }

    public HttpClient CreateSiteClient() => CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public async Task<AngleSharp.Html.Dom.IHtmlDocument> GetDocAsync(string path)
    {
        var response = await CreateSiteClient().GetAsync(path);
        return await new AngleSharp.Html.Parser.HtmlParser().ParseDocumentAsync(await response.Content.ReadAsStringAsync(), default);
    }

    /// <summary>Edits the settings row, then invalidates the cache as an admin save would.</summary>
    public async Task UpdateSettingsAsync(Action<SiteSettings> change)
    {
        var db = await Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        await using (db)
        {
            var s = await db.SiteSettings.SingleAsync();
            change(s);
            await db.SaveChangesAsync();
        }
        Services.GetRequiredService<SiteContent>().Invalidate();
    }

    public async Task UpdatePageAsync(string key, Action<SitePage> change)
    {
        var db = await Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        await using (db)
        {
            change(await db.SitePages.SingleAsync(p => p.Key == key));
            await db.SaveChangesAsync();
        }
        Services.GetRequiredService<SiteContent>().Invalidate();
    }

    public async Task UpdateBlockAsync(string key, string text)
    {
        var db = await Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        await using (db)
        {
            (await db.ContentBlocks.SingleAsync(b => b.Key == key)).Text = text;
            await db.SaveChangesAsync();
        }
        Services.GetRequiredService<SiteContent>().Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try
            {
                using var db = Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContext();
                db.Database.EnsureDeleted();
            }
            catch
            {
                // best effort cleanup of a throwaway database
            }
        }
        base.Dispose(disposing);
    }
}

public sealed class AllLiveRoutes : ILiveRoutes
{
    public Task<bool> IsLiveAsync(string pageKey) => Task.FromResult(true);
}

public sealed class AllLiveSiteFactory : SiteFactory
{
    protected override bool EverythingLive => true;
}

public sealed class DraftsSiteFactory : SiteFactory
{
    protected override bool ShowDrafts => true;
}
