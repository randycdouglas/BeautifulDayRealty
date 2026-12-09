using System.Text.RegularExpressions;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

namespace BeautifulDay.Web.Common;

/// <summary>The derivative widths of a photograph (BD section 4): 480, 800, 1200, 1600 and 2000 px, never wider than the original.</summary>
public static class MediaWidths
{
    public static readonly int[] Standard = [480, 800, 1200, 1600, 2000];

    /// <summary>The standard widths narrower than the original, plus the original's own width (capped at 2000). Never wider than the original.</summary>
    public static IReadOnlyList<int> For(int originalWidth)
    {
        var widths = Standard.Where(w => w < originalWidth).ToList();
        var top = Math.Min(originalWidth, Standard[^1]);
        if (top > 0 && !widths.Contains(top)) widths.Add(top);
        return widths;
    }

    public static int HeightFor(int width, int originalWidth, int originalHeight) =>
        width == originalWidth ? originalHeight : Math.Max(1, (int)Math.Round(width * (double)originalHeight / originalWidth));

    /// <summary>The width used for the plain <c>src</c>: the largest derivative that is at most 1200 px.</summary>
    public static int Default(int originalWidth)
    {
        var all = For(originalWidth);
        return all.Where(w => w <= 1200).DefaultIfEmpty(all.Min()).Max();
    }
}

/// <summary>What a page needs to render a photograph: <c>src</c>, <c>srcset</c> and dimensions that match the files.</summary>
public sealed record MediaImage(string Src, string SrcSet, int Width, int Height, string Alt, string FocusClass = "")
{
    /// <summary>The hero is cover-fitted into a box at least 650 px tall, so on narrow screens the file is wider than the viewport.</summary>
    /// <summary>Phones (up to 40rem wide) ask for a 480px-wide file per screen pixel instead of the full cover width: the photo sits under a dark gradient, so a slightly softer image is worth roughly half the download (2x phones fetch the 1200px file instead of 2000px).</summary>
    public static string HeroSizesFor(int width, int height) => $"(max-width: 40rem) 480px, max(100vw, {(int)Math.Ceiling(650.0 * width / Math.Max(1, height))}px)";

    public static string Url(string fileName, int width) => $"/media/{fileName}-{width}.webp";

    /// <summary>The CSS classes that keep the chosen part of a photograph in view when it is cropped (S4); blank when both focus values are centered.</summary>
    public static string FocusClassFor(int focusX, int focusY) =>
        !Media.FocusSteps.Contains(focusX) || !Media.FocusSteps.Contains(focusY) || (focusX == 50 && focusY == 50) ? "" : $"focal fx-{focusX} fy-{focusY}";

    public static MediaImage From(Media media)
    {
        var widths = MediaWidths.For(media.Width);
        var srcWidth = MediaWidths.Default(media.Width);
        return new MediaImage(
            Url(media.FileName, srcWidth),
            string.Join(", ", widths.Select(w => $"{Url(media.FileName, w)} {w}w")),
            srcWidth,
            MediaWidths.HeightFor(srcWidth, media.Width, media.Height),
            media.IsDecorative ? "" : media.Alt,
            FocusClassFor(media.FocusX, media.FocusY));
    }
}

public sealed record Derivative(int Width, int Height, byte[] Data);

public sealed record ProcessedImage(string ContentType, int Width, int Height, IReadOnlyList<Derivative> Derivatives);

/// <summary>Validates an upload and produces WebP derivatives with SkiaSharp. Re-encoding drops every metadata block, EXIF included, after the orientation has been applied.</summary>
public static class MediaProcessor
{
    public const long MaxBytes = 15L * 1024 * 1024;
    public const int MaxPixels = 40_000_000;
    public const int WebpQuality = 82;

    /// <summary>The image type from the first bytes (never from the file name or the declared content type), or null.</summary>
    public static string? DetectType(ReadOnlySpan<byte> head)
    {
        if (head.Length >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF) return "image/jpeg";
        if (head.Length >= 8 && head[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return "image/png";
        if (head.Length >= 12 && head[..4].SequenceEqual("RIFF"u8) && head[8..12].SequenceEqual("WEBP"u8)) return "image/webp";
        return null;
    }

    /// <summary>Returns the image, or the reason it was refused (the reason is shown to the admin).</summary>
    public static (ProcessedImage? Image, string? Error) Process(byte[] data)
    {
        if (data.Length == 0) return (null, "The file is empty.");
        if (data.Length > MaxBytes) return (null, "The file is larger than 15 MB.");
        var type = DetectType(data);
        if (type is null) return (null, "The file is not a JPEG, PNG or WebP photograph.");

        try
        {
            using var stream = new MemoryStream(data, writable: false);
            using var codec = SKCodec.Create(stream);
            if (codec is null) return (null, "The file could not be read as an image.");
            var info = codec.Info;
            if (info.Width <= 0 || info.Height <= 0) return (null, "The file could not be read as an image.");
            if ((long)info.Width * info.Height > MaxPixels) return (null, "The photograph has more than 40 megapixels. Please upload a smaller version.");

            using var decoded = SKBitmap.Decode(codec);
            if (decoded is null) return (null, "The file could not be read as an image.");
            using var oriented = Orient(decoded, codec.EncodedOrigin);

            var width = oriented.Width;
            var height = oriented.Height;
            var derivatives = new List<Derivative>();
            foreach (var w in MediaWidths.For(width))
            {
                var h = MediaWidths.HeightFor(w, width, height);
                using var sized = w == width && h == height
                    ? oriented.Copy()
                    : oriented.Resize(new SKImageInfo(w, h, oriented.ColorType, oriented.AlphaType), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
                if (sized is null) return (null, "The photograph could not be resized.");
                using var image = SKImage.FromBitmap(sized);
                using var encoded = image.Encode(SKEncodedImageFormat.Webp, WebpQuality);
                if (encoded is null) return (null, "The photograph could not be converted.");
                derivatives.Add(new Derivative(w, h, encoded.ToArray()));
            }
            return (new ProcessedImage(type, width, height, derivatives), null);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or TypeInitializationException)
        {
            // A hosting problem, not a bad file: the SkiaSharp native library did not load (deployment runbook, section 1.6).
            return (null, "Photograph processing is not available on this server (the image library could not be loaded). Nothing was uploaded; tell the site developer.");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return (null, "The file could not be processed as an image.");
        }
    }

    /// <summary>Applies the EXIF orientation so that the stripped result still looks upright.</summary>
    private static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default) return source.Copy();
        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var w = source.Width;
        var h = source.Height;
        var result = new SKBitmap(swap ? h : w, swap ? w : h, source.ColorType, source.AlphaType);
        using var canvas = new SKCanvas(result);
        var matrix = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => SKMatrix.Identity,
        };
        canvas.SetMatrix(matrix);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest), null);
        return result;
    }
}

/// <summary>The media folder (<c>Media:Path</c>): derivatives are <c>{base}-{width}.webp</c> with a random 32-character base name (ARCHITECTURE section 3).</summary>
public sealed partial class MediaStore(IConfiguration config, IHostEnvironment env, ILogger<MediaStore> logger)
{
    [GeneratedRegex(@"^[0-9a-f]{32}-[0-9]{2,4}\.webp$")]
    private static partial Regex DerivativeName();

    [GeneratedRegex(@"^[0-9a-f]{32}$")]
    private static partial Regex BaseName();

    public string? Folder => SitePaths.Resolve(config, SitePaths.MediaPathKey, env.ContentRootPath);

    /// <summary>The full path of a derivative, or null when the name is not one this store could have written (no path can escape the folder).</summary>
    public string? PathFor(string name)
    {
        var folder = Folder;
        if (folder is null || !DerivativeName().IsMatch(name)) return null;
        return Path.Combine(folder, name);
    }

    /// <summary>Writes every derivative under a new random base name and returns that name. Files already written are removed if one write fails.</summary>
    public async Task<string> SaveAsync(ProcessedImage image, CancellationToken ct = default)
    {
        var folder = Folder ?? throw new InvalidOperationException(SitePaths.MediaPathKey + " is not set.");
        Directory.CreateDirectory(folder);
        var name = Guid.NewGuid().ToString("N");
        var written = new List<string>();
        try
        {
            foreach (var d in image.Derivatives)
            {
                var final = Path.Combine(folder, $"{name}-{d.Width}.webp");
                var temp = final + ".tmp";
                await File.WriteAllBytesAsync(temp, d.Data, ct);
                File.Move(temp, final);
                written.Add(final);
            }
            return name;
        }
        catch
        {
            DeleteFiles(written);
            throw;
        }
    }

    public void Delete(string baseName)
    {
        var folder = Folder;
        if (folder is null || !BaseName().IsMatch(baseName) || !Directory.Exists(folder)) return;
        DeleteFiles(Directory.EnumerateFiles(folder, baseName + "-*.webp").ToList());
    }

    private void DeleteFiles(IEnumerable<string> files)
    {
        foreach (var file in files)
        {
            try { File.Delete(file); }
            catch (Exception ex) { logger.LogWarning(ex, "Could not delete media file {File}.", Path.GetFileName(file)); }
        }
    }
}

public static class MediaEndpoints
{
    /// <summary><c>GET /media/{name}</c>: a derivative from the media folder with long cache headers.</summary>
    public static void MapMedia(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/media/{name}", (string name, HttpContext context, MediaStore store) =>
        {
            var path = store.PathFor(name);
            var file = path is null ? null : new FileInfo(path);
            if (file is null || !file.Exists) return Results.NotFound();

            context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            var etag = new Microsoft.Net.Http.Headers.EntityTagHeaderValue($"\"{file.Length:x}-{file.LastWriteTimeUtc.Ticks:x}\"");
            return Results.File(file.FullName, "image/webp", lastModified: new DateTimeOffset(file.LastWriteTimeUtc), entityTag: etag);
        });
}

/// <summary>
/// The one way a photograph enters the site: validate, make the derivatives, write them to the media folder, then record the row.
/// If the row cannot be saved the files are removed again. Used by the admin upload (and by any later seeder that adds photographs).
/// </summary>
public sealed class MediaLibrary(IDbContextFactory<SiteDbContext> factory, MediaStore store, SiteContent content, ILogger<MediaLibrary> logger)
{
    public async Task<(Media? Media, string? Error)> AddAsync(byte[] data, string alt, bool decorative, MediaProvenance provenance, CancellationToken ct = default, int focusX = 50, int focusY = 50)
    {
        var (image, error) = await Task.Run(() => MediaProcessor.Process(data), ct);
        if (image is null) return (null, error ?? "The photograph could not be processed.");

        string name;
        try
        {
            name = await store.SaveAsync(image, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "A photograph could not be written to the media folder.");
            return (null, "The photograph could not be saved on the server. Nothing was uploaded.");
        }

        try
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var media = new Media
            {
                FileName = name, ContentType = image.ContentType, Bytes = data.Length, Width = image.Width, Height = image.Height,
                Alt = decorative ? "" : alt, IsDecorative = decorative,
                Source = provenance.Source, Credit = provenance.Credit, SourceUrl = provenance.SourceUrl, License = provenance.License,
                AcquiredOn = provenance.AcquiredOn, RightsNote = provenance.RightsNote,
                FocusX = focusX, FocusY = focusY,
            };
            db.Media.Add(media);
            await db.SaveChangesAsync(ct);
            content.Invalidate();
            return (media, null);
        }
        catch (Exception ex)
        {
            store.Delete(name);
            logger.LogError(ex, "A photograph row could not be saved; its files were removed.");
            return (null, "The photograph could not be saved. Nothing was uploaded.");
        }
    }
}

/// <summary>Where a photograph came from (V1.9). A stock photograph also needs its credit, its own page address, its license and the date it was taken from the library.</summary>
public sealed record MediaProvenance(MediaSource Source, string Credit = "", string SourceUrl = "", string License = "", DateOnly? AcquiredOn = null, string RightsNote = "")
{
    /// <summary>Form field name to message; empty when the provenance is acceptable.</summary>
    public Dictionary<string, string> Validate()
    {
        var errors = new Dictionary<string, string>();
        if (Source == MediaSource.Unknown) errors["Source"] = "Choose where the photograph came from.";
        if (Credit.Length > 200) errors["Credit"] = "The credit must be 200 characters or fewer.";
        if (SourceUrl.Length > 500) errors["SourceUrl"] = "The source address must be 500 characters or fewer.";
        if (License.Length > 100) errors["License"] = "The license must be 100 characters or fewer.";
        if (RightsNote.Length > 500) errors["RightsNote"] = "The rights note must be 500 characters or fewer.";
        if (Source == MediaSource.Stock)
        {
            if (Credit.Length == 0) errors.TryAdd("Credit", "Enter the photographer, as shown on the stock library page.");
            if (SourceUrl.Length == 0) errors.TryAdd("SourceUrl", "Enter the address of the photograph's own page on the stock library.");
            else if (!SettingsValidator.IsHttpsUrl(SourceUrl)) errors.TryAdd("SourceUrl", "The source address must start with https://.");
            else if (License.Length == 0) errors.TryAdd("SourceUrl", "Use the photograph's own page on unsplash.com or pexels.com.");
            if (AcquiredOn is null) errors.TryAdd("AcquiredOn", "Enter the date the photograph was downloaded, as year-month-day.");
        }
        return errors;
    }

    /// <summary>Reads the provenance fields of a posted form (field names equal the property names).</summary>
    public static MediaProvenance FromForm(Func<string, string> field)
    {
        var source = Enum.TryParse<MediaSource>(field("Source"), out var s) && Enum.IsDefined(s) ? s : MediaSource.Unknown;
        DateOnly? acquired = DateOnly.TryParseExact(field("AcquiredOn"), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d) ? d : null;
        var url = field("SourceUrl").Trim();
        var license = field("License").Trim();
        if (source == MediaSource.Stock)
        {
            // The form no longer asks for the license or the date: both follow from the library page and the day of entry.
            if (license.Length == 0) license = LicenseFor(url);
            acquired ??= DateOnly.FromDateTime(DateTime.UtcNow);
        }
        return new MediaProvenance(source, field("Credit").Trim(), url, license, acquired, field("RightsNote"));
    }

    /// <summary>The license implied by a stock library page address; empty when the library is not recognized.</summary>
    public static string LicenseFor(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return "";
        var host = uri.Host.ToLowerInvariant();
        if (host == "unsplash.com" || host.EndsWith(".unsplash.com")) return "Unsplash License";
        if (host == "pexels.com" || host.EndsWith(".pexels.com")) return "Pexels License";
        return "";
    }
}
