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

    /// <summary>Test-only admin created by the first-admin bootstrap (a throwaway value for a throwaway database).</summary>
    public const string AdminEmail = "admin@example.test";
    public const string AdminPassword = "Test-only-password-12345";

    /// <summary>A throwaway media folder, so uploads in tests never touch the project folder.</summary>
    public string MediaFolder { get; } = Path.Combine(Path.GetTempPath(), "bdr-media-" + Guid.NewGuid().ToString("N"));

    protected virtual string? LoginPermits => "100000";
    protected virtual bool EverythingLive => false;
    protected virtual bool ShowDrafts => false;
    protected virtual string? BootstrapEmail => AdminEmail;
    protected virtual string? BootstrapPassword => AdminPassword;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default",
            $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true");
        builder.UseSetting("Media:Path", MediaFolder);
        // Many tests sign in from the same (unset) client address; the sign-in limit itself is tested with its real values (S10 H-10).
        if (LoginPermits is not null) builder.UseSetting("Security:LoginRateLimit:Permits", LoginPermits);
        if (BootstrapEmail is not null) builder.UseSetting("Admin:Email", BootstrapEmail);
        if (BootstrapPassword is not null) builder.UseSetting("Admin:Password", BootstrapPassword);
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


    /// <summary>Uploads a synthetic portrait (never a real one) through the media library and returns its row.</summary>
    public async Task<Media> AddPortraitAsync(MediaSource source = MediaSource.OwnerSupplied, string alt = "Portrait of a team member", int focusX = 50, int focusY = 50)
    {
        var library = Services.GetRequiredService<MediaLibrary>();
        var (media, error) = await library.AddAsync(TestImages.Make(900, 1200), alt, false, new MediaProvenance(source, Credit: source == MediaSource.Stock ? "Someone" : ""), focusX: focusX, focusY: focusY);
        return media ?? throw new InvalidOperationException(error);
    }

    public async Task UpdateAgentAsync(string slug, Action<Agent> change)
    {
        var db = await Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        await using (db)
        {
            change(await db.Agents.SingleAsync(a => a.Slug == slug));
            await db.SaveChangesAsync();
        }
        Services.GetRequiredService<SiteContent>().Invalidate();
    }

    /// <summary>Gives the agent a synthetic card portrait and approves her, then invalidates the cache.</summary>
    public async Task<Media> MakeAgentPublicAsync(string slug)
    {
        var portrait = await AddPortraitAsync(alt: "Portrait of " + slug);
        await UpdateAgentAsync(slug, a => { a.PhotoMediaId = portrait.Id; a.Approved = true; });
        return portrait;
    }

    /// <summary>Back to the seeded state: nobody approved, no portraits chosen, no hand edits to the fields the tests touch.</summary>
    public async Task ResetAgentsAsync()
    {
        var db = await Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        await using (db)
        {
            foreach (var a in await db.Agents.ToListAsync())
            {
                a.Approved = false; a.PhotoMediaId = null; a.ProfilePhotoMediaId = null; a.Bio = ""; a.Email = ""; a.Name = Seeder.LoadAgents().Single(s => s.Slug == a.Slug).Name;
                a.Role = Seeder.LoadAgents().Single(s => s.Slug == a.Slug).Role;
            }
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
        if (disposing)
        {
            try { if (Directory.Exists(MediaFolder)) Directory.Delete(MediaFolder, true); } catch { /* temp folder */ }
        }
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

/// <summary>No <c>Admin:Email</c> or <c>Admin:Password</c>: nobody can sign in, but the site starts.</summary>
public sealed class NoAdminSiteFactory : SiteFactory
{
    protected override string? BootstrapEmail => null;
    protected override string? BootstrapPassword => null;
}

/// <summary>A bootstrap password shorter than 12 characters: no admin is created, the site starts.</summary>
public sealed class WeakPasswordSiteFactory : SiteFactory
{
    protected override string? BootstrapPassword => "short";
}
