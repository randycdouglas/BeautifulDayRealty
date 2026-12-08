using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using SkiaSharp;

namespace BeautifulDay.Tests;

public class SettingsValidatorTests
{
    [Theory]
    [InlineData("https://search.example.com", true)]
    [InlineData("https://search.beautifuldayrealty.com", true)]
    [InlineData("https://localhost:7102", true)]
    [InlineData("HTTPS://Search.Example.com", true)]
    [InlineData("http://search.example.com", false)]
    [InlineData("https://search.example.com/", false)]
    [InlineData("https://search.example.com/search", false)]
    [InlineData("https://search.example.com?x=1", false)]
    [InlineData("https://search.example.com#top", false)]
    [InlineData("https://user@search.example.com", false)]
    [InlineData("search.example.com", false)]
    [InlineData("ftp://search.example.com", false)]
    [InlineData("https://search example.com", false)]
    [InlineData("javascript:alert(1)", false)]
    public void SearchBaseUrl_is_an_https_origin_without_path(string value, bool ok)
    {
        var settings = new SiteSettings { LegalName = "A", DisplayName = "A", SearchBaseUrl = value };
        Assert.Equal(!ok, SettingsValidator.Validate(settings).ContainsKey(nameof(SiteSettings.SearchBaseUrl)));
    }

    [Fact]
    public void Blank_search_address_is_allowed_and_hides_search_links()
    {
        Assert.Empty(SettingsValidator.Validate(new SiteSettings { LegalName = "A", DisplayName = "A", SearchBaseUrl = "" }));
    }

    [Fact]
    public void Names_are_required_and_a_verified_phone_needs_a_number()
    {
        var errors = SettingsValidator.Validate(new SiteSettings { PhoneVerified = true });
        Assert.Contains(nameof(SiteSettings.LegalName), errors.Keys);
        Assert.Contains(nameof(SiteSettings.DisplayName), errors.Keys);
        Assert.Contains(nameof(SiteSettings.PhoneVerified), errors.Keys);
    }

    [Theory]
    [InlineData("one@example.com", true)]
    [InlineData("one@example.com, two@example.org", true)]
    [InlineData("one@example.com;two@example.org", true)]
    [InlineData("one@example", false)]
    [InlineData("one@example.com two@example.org", false)]
    [InlineData("not an email", false)]
    public void Notification_addresses_must_each_be_an_email(string value, bool ok)
    {
        var errors = SettingsValidator.Validate(new SiteSettings { LegalName = "A", DisplayName = "A", LeadNotifyEmails = value });
        Assert.Equal(!ok, errors.ContainsKey(nameof(SiteSettings.LeadNotifyEmails)));
    }

    [Theory]
    [InlineData("https://www.facebook.com/example", true)]
    [InlineData("http://www.facebook.com/example", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("www.facebook.com", false)]
    public void Social_links_must_be_https_addresses(string value, bool ok)
    {
        var errors = SettingsValidator.Validate(new SiteSettings { LegalName = "A", DisplayName = "A", FacebookUrl = value });
        Assert.Equal(!ok, errors.ContainsKey(nameof(SiteSettings.FacebookUrl)));
    }
}

public class ReturnUrlTests
{
    [Theory]
    [InlineData(null, "/admin")]
    [InlineData("", "/admin")]
    [InlineData("/admin/settings", "/admin/settings")]
    [InlineData("/admin/pages/buy?saved=1", "/admin/pages/buy?saved=1")]
    [InlineData("/account/password", "/account/password")]
    [InlineData("//evil.example/admin", "/admin")]
    [InlineData("/\\evil.example", "/admin")]
    [InlineData("https://evil.example/admin", "/admin")]
    [InlineData("/buy", "/admin")]
    [InlineData("/administrator", "/admin")]
    [InlineData("/admin\r\nSet-Cookie: x=1", "/admin")]
    public void Return_url_stays_inside_admin(string? input, string expected) => Assert.Equal(expected, AdminHostRules.SafeReturnUrl(input));
}

public class MediaWidthTests
{
    [Theory]
    [InlineData(4000, new[] { 480, 800, 1200, 1600, 2000 })]
    [InlineData(2000, new[] { 480, 800, 1200, 1600, 2000 })]
    [InlineData(1600, new[] { 480, 800, 1200, 1600 })]
    [InlineData(1000, new[] { 480, 800, 1000 })]
    [InlineData(481, new[] { 480, 481 })]
    [InlineData(480, new[] { 480 })]
    [InlineData(300, new[] { 300 })]
    public void Derivatives_are_never_wider_than_the_original(int original, int[] expected)
    {
        var widths = MediaWidths.For(original);
        Assert.Equal(expected, widths);
        Assert.All(widths, w => Assert.True(w <= original));
    }

    [Theory]
    [InlineData(4000, 1200)]
    [InlineData(1000, 1000)]
    [InlineData(300, 300)]
    public void The_plain_src_is_the_largest_copy_up_to_1200(int original, int expected) => Assert.Equal(expected, MediaWidths.Default(original));
}

public class MediaProcessorTests
{
    private static SKBitmap Decode(byte[] webp) => SKBitmap.Decode(webp)!;

    [Fact]
    public void A_photo_gets_webp_derivatives_no_wider_than_the_original()
    {
        var (image, error) = MediaProcessor.Process(TestImages.Make(3000, 2000));
        Assert.Null(error);
        Assert.NotNull(image);
        Assert.Equal((3000, 2000), (image!.Width, image.Height));
        Assert.Equal([480, 800, 1200, 1600, 2000], image.Derivatives.Select(d => d.Width));
        foreach (var d in image.Derivatives)
        {
            Assert.True(d.Width <= image.Width);
            Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(d.Data, 0, 4));
            Assert.Equal("WEBP", System.Text.Encoding.ASCII.GetString(d.Data, 8, 4));
            using var bitmap = Decode(d.Data);
            Assert.Equal((d.Width, d.Height), (bitmap.Width, bitmap.Height));
        }
    }

    [Fact]
    public void A_small_photo_is_not_enlarged()
    {
        var (image, _) = MediaProcessor.Process(TestImages.Make(300, 200, SKEncodedImageFormat.Png));
        var only = Assert.Single(image!.Derivatives);
        Assert.Equal((300, 200), (only.Width, only.Height));
    }

    [Fact]
    public void Exif_is_applied_then_stripped()
    {
        var jpeg = TestImages.WithExif(TestImages.Make(300, 200), orientation: 6, make: "SECRETCAMERA");
        using (var codec = SKCodec.Create(new MemoryStream(jpeg)))
        {
            Assert.Equal(SKEncodedOrigin.RightTop, codec!.EncodedOrigin); // the fixture really carries the EXIF block
        }
        Assert.Contains("SECRETCAMERA", System.Text.Encoding.ASCII.GetString(jpeg));

        var (image, error) = MediaProcessor.Process(jpeg);
        Assert.Null(error);
        Assert.Equal((200, 300), (image!.Width, image.Height)); // rotated upright
        foreach (var d in image.Derivatives)
        {
            var text = System.Text.Encoding.ASCII.GetString(d.Data);
            Assert.DoesNotContain("SECRETCAMERA", text);
            Assert.DoesNotContain("Exif", text);
            using var codec = SKCodec.Create(new MemoryStream(d.Data));
            Assert.Equal(SKEncodedOrigin.TopLeft, codec!.EncodedOrigin);
        }
        // The red square was top-left in the stored picture; turned 90 degrees clockwise it is top-right.
        using var bitmap = Decode(image.Derivatives[^1].Data);
        var pixel = bitmap.GetPixel(bitmap.Width - 4, 4);
        Assert.True(pixel.Red > 180 && pixel.Green < 90 && pixel.Blue < 90, $"top-right pixel is {pixel}");
        var opposite = bitmap.GetPixel(4, 4);
        Assert.False(opposite.Red > 180 && opposite.Green < 90, "top-left should not be red after rotation");
    }

    [Fact]
    public void Non_images_are_refused_whatever_they_are_called()
    {
        Assert.NotNull(MediaProcessor.Process("this is not an image"u8.ToArray()).Error);
        Assert.NotNull(MediaProcessor.Process("<svg xmlns='http://www.w3.org/2000/svg'><script>alert(1)</script></svg>"u8.ToArray()).Error);
        Assert.NotNull(MediaProcessor.Process("GIF89a\x01\0\x01\0"u8.ToArray()).Error);
        Assert.NotNull(MediaProcessor.Process([]).Error);
    }

    [Fact]
    public void A_file_with_image_magic_but_no_image_inside_is_refused()
    {
        var bytes = new byte[2000];
        bytes[0] = 0xFF; bytes[1] = 0xD8; bytes[2] = 0xFF;
        Assert.NotNull(MediaProcessor.Process(bytes).Error);
        var png = new byte[2000];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(png, 0);
        Assert.NotNull(MediaProcessor.Process(png).Error);
    }

    [Fact]
    public void Files_over_15_MB_are_refused()
    {
        var bytes = new byte[(15 * 1024 * 1024) + 1];
        bytes[0] = 0xFF; bytes[1] = 0xD8; bytes[2] = 0xFF;
        Assert.Contains("15 MB", MediaProcessor.Process(bytes).Error);
    }

    [Fact]
    public void An_enormous_picture_is_refused_before_it_is_decoded()
    {
        var (image, error) = MediaProcessor.Process(TestImages.PngClaiming(10000, 10000));
        Assert.Null(image);
        Assert.Contains("megapixels", error);
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, "image/jpeg")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0 }, "image/png")]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x45, 0x42, 0x50 }, "image/webp")]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61 }, null)]
    [InlineData(new byte[] { 0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x41, 0x56, 0x45 }, null)]
    public void Type_comes_from_the_magic_bytes(byte[] head, string? expected) => Assert.Equal(expected, MediaProcessor.DetectType(head));
}

public class LaunchChecklistTests
{
    private static IConfiguration Config(Dictionary<string, string?> values) => new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static SiteSettings Fresh() => new() { LegalName = "A", DisplayName = "A", SearchBaseUrl = "https://search.beautifuldayrealty.com" };

    [Fact]
    public void A_fresh_database_has_open_gates()
    {
        var gates = LaunchChecklist.Gates(Fresh(), Config(new() { ["Site:CanonicalOrigin"] = "https://localhost:7101" }));
        Assert.Equal(["G1", "G2", "G3", "G4", "G5", "G6", "G7", "G8", "G9"], gates.Select(g => g.Id));
        Assert.Equal(["G1", "G2", "G3", "G4", "G5", "G6", "G7", "G9"], gates.Where(g => !g.Met).Select(g => g.Id));
    }

    [Fact]
    public void Each_gate_closes_when_its_condition_is_met()
    {
        var settings = Fresh();
        settings.Phone = "x"; settings.PhoneVerified = true; settings.LicenseText = "L"; settings.PrivacyVersion = "v1"; settings.LeadNotifyEmails = "a@example.com";
        var config = Config(new()
        {
            ["Site:CanonicalOrigin"] = "https://www.beautifuldayrealty.com", ["Site:RedirectHosts:0"] = "beautifuldayrealty.com", ["Admin:Hosts:0"] = "admin.beautifuldayrealty.com",
            ["Email:Host"] = "smtp.example.test", ["Email:Port"] = "587", ["Email:User"] = "mailer", ["Email:Password"] = "secret-value", ["Email:From"] = "leads@example.test", ["Site:LaunchApproved"] = "true",
        });
        var open = LaunchChecklist.Gates(settings, config, photographyReady: true).Where(g => !g.Met).Select(g => g.Id).ToList();
        Assert.Equal(["G5"], open); // until Karly is approved
    }

    [Fact]
    public void An_unverified_phone_leaves_G1_open_and_a_bad_search_address_leaves_G8_open()
    {
        var settings = Fresh();
        settings.Phone = "x"; settings.PhoneVerified = false; settings.SearchBaseUrl = "http://search.example.com";
        var open = LaunchChecklist.Gates(settings, Config([])).Where(g => !g.Met).Select(g => g.Id).ToList();
        Assert.Contains("G1", open);
        Assert.Contains("G8", open);
    }
}

public class SchemaScriptTests
{
    [Fact]
    public void The_schema_script_carries_every_migration_including_identity_and_no_content_rows()
    {
        using var db = new SiteDbContext(new DbContextOptionsBuilder<SiteDbContext>().UseSqlServer("Server=unused;Database=unused").Options);
        var sql = db.GetService<IMigrator>().GenerateScript(options: MigrationsSqlGenerationOptions.Idempotent);
        foreach (var id in db.Database.GetMigrations()) Assert.Contains(id, sql);
        Assert.Contains("AddIdentityAndMedia", sql);
        Assert.Contains("CREATE TABLE [AspNetUsers]", sql);
        foreach (var table in new[] { "SitePages", "ContentBlocks", "Faqs", "SiteSettings", "AspNetRoles", "AspNetUsers", "Media" })
        {
            Assert.DoesNotContain($"INSERT INTO [{table}]", sql);
        }
    }
}

public class LaunchChecklistTeamTests
{
    [Fact]
    public void G5_is_met_once_the_broker_is_public()
    {
        var settings = new SiteSettings { LegalName = "A", DisplayName = "A" };
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
        Assert.False(LaunchChecklist.Gates(settings, config).Single(g => g.Id == "G5").Met);
        var g5 = LaunchChecklist.Gates(settings, config, agentApproved: true).Single(g => g.Id == "G5");
        Assert.True(g5.Met);
        Assert.Equal("/admin/team", g5.Href);
    }
}
