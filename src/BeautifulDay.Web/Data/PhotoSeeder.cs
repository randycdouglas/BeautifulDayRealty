using System.Text.Json;
using BeautifulDay.Web.Common;
using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Web.Data;

/// <summary>
/// The V1 photo seed set (<c>photos-1</c>, V1.10): the four stock photographs of the home page, run through the media pipeline
/// into the media folder, recorded as <see cref="Media"/> rows with <see cref="MediaSource.Stock"/> and their provenance, and assigned
/// to their page slot only when that slot is empty. Once-only: a photograph replaced or removed in admin does not come back.
/// </summary>
public static class PhotoSeeder
{
    public const string SetName = "photos-1";

    /// <summary><c>Set</c> names the seed set (default photos-1); <c>Replaces</c> is the source URL of the photograph this one supersedes in its slot; the focal point is 0 to 100 in steps of 25.</summary>
    public sealed record SeedPhoto(string Slot, string File, string Alt, string Credit, string SourceUrl, string License, string AcquiredOn, string RightsNote, string? Set = null, string? Replaces = null, int FocusX = 50, int FocusY = 50)
    {
        public string SetId => string.IsNullOrWhiteSpace(Set) ? SetName : Set;
    }
    public sealed record SeedPhotos(List<SeedPhoto> Photos);

    /// <summary>The page and column each slot fills: H1 is the home hero, S1 to S4 are the card photographs of Buy, Sell, Relocate and Rentals.</summary>
    public static (string PageKey, bool Hero) SlotTarget(string slot) => slot switch
    {
        "H1" => ("home", true),
        "S1" => ("buy", false),
        "S2" => ("sell", false),
        "S3" => ("relocate", false),
        "S4" => ("rentals", false),
        _ => throw new InvalidOperationException($"Unknown photo slot {slot}."),
    };

    public static SeedPhotos Load()
    {
        using var stream = typeof(PhotoSeeder).Assembly.GetManifestResourceStream("BeautifulDay.Web.Data.Seed.photos.json")
            ?? throw new InvalidOperationException("photos.json is not embedded.");
        return JsonSerializer.Deserialize<SeedPhotos>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("photos.json is empty.");
    }

    public static string PhotoFolder(string contentRoot) => Path.Combine(contentRoot, "Data", "Seed", "photos");

    public static async Task SeedAsync(IServiceProvider services)
    {
        var logger = services.GetService<ILoggerFactory>()?.CreateLogger(typeof(PhotoSeeder));
        var factory = services.GetRequiredService<IDbContextFactory<SiteDbContext>>();
        var library = services.GetRequiredService<MediaLibrary>();
        var store = services.GetRequiredService<MediaStore>();
        var env = services.GetRequiredService<IHostEnvironment>();

        await using var db = await factory.CreateDbContextAsync();
        if (store.Folder is null)
        {
            logger?.LogWarning("Photo seed skipped: {Key} is not set, so there is nowhere to write the photographs.", SitePaths.MediaPathKey);
            return;
        }

        var folder = PhotoFolder(env.ContentRootPath);
        var all = Load().Photos;
        foreach (var setId in all.Select(p => p.SetId).Distinct().Order().ToList())
        {
            if (await db.SeedSets.AnyAsync(s => s.Name == setId)) continue;
            if (!await SeedSetAsync(db, library, logger, folder, setId, all.Where(p => p.SetId == setId).ToList())) return;
        }
        await ReattachEmptyCardsAsync(db, all);
        services.GetRequiredService<SiteContent>().Invalidate();
    }

    /// <summary>A service page left with no card or hero photograph gets its seeded card photograph back, so its home page card shows again.</summary>
    private static async Task ReattachEmptyCardsAsync(SiteDbContext db, List<SeedPhoto> all)
    {
        foreach (var photo in all.Where(p => p.Slot is "S1" or "S2" or "S3" or "S4"))
        {
            var (pageKey, _) = SlotTarget(photo.Slot);
            var page = await db.SitePages.FirstOrDefaultAsync(p => p.Key == pageKey);
            if (page is null || page.CardMediaId is not null || page.HeroMediaId is not null) continue;
            var media = await db.Media.FirstOrDefaultAsync(m => m.SourceUrl == photo.SourceUrl);
            if (media is null) continue;
            page.CardMediaId = media.Id;
        }
        await db.SaveChangesAsync();
    }

    private static async Task<bool> SeedSetAsync(SiteDbContext db, MediaLibrary library, ILogger? logger, string folder, string setId, List<SeedPhoto> photos)
    {
        foreach (var photo in photos)
        {
            var path = Path.Combine(folder, photo.File);
            if (!File.Exists(path))
            {
                logger?.LogWarning("Photo seed incomplete: {File} is missing from {Folder}; it will be tried again at the next start.", photo.File, folder);
                return false;
            }

            var media = await db.Media.FirstOrDefaultAsync(m => m.SourceUrl == photo.SourceUrl);
            if (media is null)
            {
                var provenance = new MediaProvenance(MediaSource.Stock, photo.Credit, photo.SourceUrl, photo.License, DateOnly.Parse(photo.AcquiredOn, System.Globalization.CultureInfo.InvariantCulture), photo.RightsNote);
                var (added, error) = await library.AddAsync(await File.ReadAllBytesAsync(path), photo.Alt, false, provenance, focusX: photo.FocusX, focusY: photo.FocusY);
                if (added is null)
                {
                    logger?.LogWarning("Photo seed incomplete: {File} could not be added ({Error}); it will be tried again at the next start.", photo.File, error);
                    return false;
                }
                media = await db.Media.FirstAsync(m => m.Id == added.Id);
            }

            var (pageKey, hero) = SlotTarget(photo.Slot);
            var page = await db.SitePages.Include(p => p.HeroMedia).FirstOrDefaultAsync(p => p.Key == pageKey);
            if (page is null) continue;
            var replaceable = photo.Replaces is not null && page.HeroMedia?.SourceUrl == photo.Replaces;
            if (hero && (page.HeroMediaId is null || replaceable)) page.HeroMediaId = media.Id;
            else if (!hero && page.CardMediaId is null) page.CardMediaId = media.Id;
            await db.SaveChangesAsync();
        }

        db.SeedSets.Add(new SeedSet { Name = setId, AppliedUtc = DateTime.UtcNow });
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            logger?.LogWarning("Photo seed marker skipped: another instance recorded it first.");
        }
        return true;
    }
}
