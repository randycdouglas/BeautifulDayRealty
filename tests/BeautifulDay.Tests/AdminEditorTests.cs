using System.Net;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace BeautifulDay.Tests;

public class AdminContentTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private readonly Task<AdminSession> admin = AdminSession.SignedInAsync(factory);

    private async Task<HttpResponseMessage> SaveSettingsAsync(Dictionary<string, string?> values) =>
        await (await admin).SubmitAsync("/admin/settings", "settings", values);

    private SiteContent Cache => factory.Services.GetRequiredService<SiteContent>();

    [Fact]
    public async Task Editing_phone_and_hours_changes_the_public_site_without_a_restart()
    {
        var before = await factory.GetDocAsync("/");
        Assert.Empty(before.QuerySelectorAll("a[href^='tel:']"));

        var response = await SaveSettingsAsync(new() { ["Phone"] = "(985) 555-0142", ["PhoneVerified"] = "on", ["HoursText"] = "Mon-Fri 9-5\nSat by appointment", ["Email"] = "hello@example.test" });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/admin/settings?saved=1", AdminSession.Location(response));

        var after = await factory.GetDocAsync("/");
        Assert.Equal("tel:9855550142", after.QuerySelector("footer a[href^='tel:']")!.GetAttribute("href"));
        Assert.Contains("Sat by appointment", after.QuerySelector(".nap__hours")!.TextContent);
        Assert.Equal("mailto:hello@example.test", after.QuerySelector("footer a[href^='mailto:']")!.GetAttribute("href"));

        var page = await (await admin).GetDocAsync("/admin/settings?saved=1");
        Assert.NotNull(page.QuerySelector("[role=status]"));
        Assert.Equal("(985) 555-0142", ((IHtmlInputElement)page.QuerySelector("#Phone")!).Value);

        // blanking hides it again
        await SaveSettingsAsync(new() { ["Phone"] = "", ["PhoneVerified"] = null, ["HoursText"] = "", ["Email"] = "" });
        var blank = await factory.GetDocAsync("/");
        Assert.Empty(blank.QuerySelectorAll("a[href^='tel:']"));
        Assert.Empty(blank.QuerySelectorAll(".nap__hours"));
    }

    [Theory]
    [InlineData("http://search.example.com")]
    [InlineData("https://search.example.com/")]
    [InlineData("https://search.example.com/search")]
    [InlineData("https://search.example.com?x=1")]
    [InlineData("search.example.com")]
    public async Task SearchBaseUrl_that_is_not_an_https_origin_is_refused_and_nothing_is_saved(string value)
    {
        Cache.Invalidate();
        var before = (await Cache.GetAsync()).Settings.SearchBaseUrl;
        var response = await SaveSettingsAsync(new() { ["SearchBaseUrl"] = value, ["Tagline"] = "Should not be saved" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = await AdminSession.ParseAsync(response);
        Assert.Contains("https address with no path", doc.QuerySelector(".error-summary")!.TextContent);
        var input = (IHtmlInputElement)doc.QuerySelector("#SearchBaseUrl")!;
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Contains("SearchBaseUrl-error", input.GetAttribute("aria-describedby"));
        Assert.Equal(value, input.Value); // what was typed is kept
        Cache.Invalidate();
        var after = await Cache.GetAsync();
        Assert.Equal(before, after.Settings.SearchBaseUrl);
        Assert.NotEqual("Should not be saved", after.Settings.Tagline);
    }

    [Fact]
    public async Task SearchBaseUrl_accepts_an_https_origin_and_can_be_cleared()
    {
        Assert.Equal(HttpStatusCode.Redirect, (await SaveSettingsAsync(new() { ["SearchBaseUrl"] = "https://search.example.com" })).StatusCode);
        Assert.Equal("https://search.example.com", (await Cache.GetAsync()).Settings.SearchBaseUrl);
        Assert.Equal(HttpStatusCode.Redirect, (await SaveSettingsAsync(new() { ["SearchBaseUrl"] = "" })).StatusCode);
        Assert.Equal("", (await Cache.GetAsync()).Settings.SearchBaseUrl);
    }

    [Fact]
    public async Task A_verified_phone_needs_a_number_and_names_are_required()
    {
        var response = await SaveSettingsAsync(new() { ["Phone"] = "", ["PhoneVerified"] = "on", ["LegalName"] = "" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = (await AdminSession.ParseAsync(response)).QuerySelector(".error-summary")!.TextContent;
        Assert.Contains("legal name", list);
        Assert.Contains("phone number before marking", list);
    }

    [Fact]
    public async Task Editing_a_page_title_changes_the_public_title_and_unpublishing_a_service_page_removes_it()
    {
        var response = await (await admin).SubmitAsync("/admin/pages/rentals", "page", new() { ["Title"] = "Renting Differently | Test", ["MetaDescription"] = "A new description." });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var doc = await factory.GetDocAsync("/rentals");
        Assert.Equal("Renting Differently | Test", doc.Title);
        Assert.Equal("A new description.", doc.QuerySelector("meta[name=description]")!.GetAttribute("content"));

        await (await admin).SubmitAsync("/admin/pages/rentals", "page", new() { ["Published"] = null });
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/rentals")).StatusCode);
        Assert.DoesNotContain((await factory.GetDocAsync("/")).QuerySelectorAll("header a"), a => a.GetAttribute("href") == "/rentals");

        await (await admin).SubmitAsync("/admin/pages/rentals", "page", new() { ["Published"] = "on" });
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateSiteClient().GetAsync("/rentals")).StatusCode);
    }

    [Fact]
    public async Task Only_the_four_service_pages_can_be_switched_off_and_a_title_is_required()
    {
        var doc = await (await admin).GetDocAsync("/admin/pages/contact");
        Assert.Null(doc.QuerySelector("#Published"));
        var post = await (await admin).SubmitAsync("/admin/pages/contact", "page", new() { ["Published"] = null });
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateSiteClient().GetAsync("/contact")).StatusCode); // still live

        var empty = await (await admin).SubmitAsync("/admin/pages/contact", "page", new() { ["Title"] = "" });
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.Contains("Enter the page title", await empty.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Editing_a_headline_changes_the_public_page_and_a_blank_block_hides_its_element()
    {
        var response = await (await admin).SubmitAsync("/admin/content/sell", "content", new() { ["sell.1.headline"] = "A new selling headline" });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("A new selling headline", (await factory.GetDocAsync("/sell")).QuerySelector("h1")!.TextContent.Trim());

        await (await admin).SubmitAsync("/admin/content/sell", "content", new() { ["sell.1.headline"] = "" });
        Assert.Empty((await factory.GetDocAsync("/sell")).QuerySelectorAll("h1"));
    }

    [Fact]
    public async Task Content_is_grouped_by_page_and_an_untouched_save_changes_nothing()
    {
        var groups = await (await admin).GetDocAsync("/admin/content");
        var links = groups.QuerySelectorAll(".group-list a").Select(a => a.GetAttribute("href")).ToList();
        Assert.Contains("/admin/content/home", links);
        Assert.Contains("/admin/content/buy", links);

        await using var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        var before = await db.ContentBlocks.AsNoTracking().Where(b => b.Key.StartsWith("home.")).ToDictionaryAsync(b => b.Key, b => (b.Text, b.UpdatedUtc));
        var response = await (await admin).SubmitAsync("/admin/content/home", "content", []);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var after = await db.ContentBlocks.AsNoTracking().Where(b => b.Key.StartsWith("home.")).ToDictionaryAsync(b => b.Key, b => (b.Text, b.UpdatedUtc));
        Assert.Equal(before, after); // line-ending round trip does not count as an edit
    }

    [Fact]
    public async Task Faqs_can_be_added_edited_unpublished_and_deleted_and_do_not_return()
    {
        var session = await admin;
        var add = await session.SubmitAsync("/admin/faqs/new", "faq", new() { ["PageKey"] = "sell", ["Question"] = "Is this a new question?", ["Answer"] = "Yes, it is.\n\nTruly.", ["SortOrder"] = "", ["Published"] = "on" });
        Assert.Equal(HttpStatusCode.Redirect, add.StatusCode);
        var editUrl = AdminSession.Location(add)!.Split('?')[0];
        Assert.Matches(@"^/admin/faqs/\d+$", editUrl);
        var sell = await factory.GetDocAsync("/sell");
        Assert.Contains(sell.QuerySelectorAll("details.faq summary"), s => s.TextContent == "Is this a new question?");

        await session.SubmitAsync(editUrl, "faq", new() { ["Question"] = "Is this an edited question?" });
        Assert.Contains((await factory.GetDocAsync("/sell")).QuerySelectorAll("details.faq summary"), s => s.TextContent == "Is this an edited question?");

        await session.SubmitAsync(editUrl, "faq", new() { ["Published"] = null });
        Assert.DoesNotContain((await factory.GetDocAsync("/sell")).QuerySelectorAll("details.faq summary"), s => s.TextContent.Contains("edited question"));
        Assert.Contains("Not published", await (await session.GetAsync("/admin/faqs")).Content.ReadAsStringAsync());

        var confirm = await session.GetDocAsync(editUrl + "/delete");
        Assert.Contains("permanently", confirm.QuerySelector("main")!.TextContent);
        var deleted = await session.SubmitAsync(editUrl + "/delete", "faq-delete", []);
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await session.GetAsync(editUrl)).StatusCode);

        // The seeder must not bring a deleted question back on a later start.
        await Seeder.SeedAsync(factory.Services, factory.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>());
        Cache.Invalidate();
        Assert.DoesNotContain((await factory.GetDocAsync("/sell")).QuerySelectorAll("details.faq summary"), s => s.TextContent.Contains("edited question"));
    }

    [Fact]
    public async Task A_faq_needs_a_question_and_an_answer_and_a_listed_page()
    {
        var response = await (await admin).SubmitAsync("/admin/faqs/new", "faq", new() { ["PageKey"] = "contact", ["Question"] = "", ["Answer"] = "", ["SortOrder"] = "abc" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = (await AdminSession.ParseAsync(response)).QuerySelector(".error-summary")!.TextContent;
        Assert.Contains("Enter the question", text);
        Assert.Contains("Enter the answer", text);
        Assert.Contains("whole number", text);
        Assert.Contains("listed pages", text);
    }

    [Fact]
    public async Task The_dashboard_says_not_ready_to_launch_on_a_fresh_database_and_lists_each_open_gate()
    {
        var doc = await (await admin).GetDocAsync("/admin");
        Assert.Contains(doc.QuerySelectorAll(".status"), s => s.TextContent.Contains("Not ready to launch"));
        Assert.Null(doc.QuerySelector("details.admin-panel--collapsible[open]"));   // the checklists start collapsed
        var open = doc.QuerySelectorAll(".checklist__item--open").Select(i => i.TextContent).ToList();
        foreach (var gate in new[] { "G1", "G2", "G4", "G5", "G6" })
        {
            Assert.Contains(open, text => text.Contains(gate + ":"));
        }
        Assert.Contains(doc.QuerySelectorAll("h2"), h => h.TextContent == "Recommended");
    }
}

public class AdminMediaTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private readonly Task<AdminSession> admin = AdminSession.SignedInAsync(factory);

    private async Task<HttpResponseMessage> UploadAsync(byte[] data, string fileName, string? alt, bool decorative = false)
    {
        var values = new Dictionary<string, string?> { ["Alt"] = alt ?? "", ["Source"] = "OwnerSupplied", ["IsDecorative"] = decorative ? "on" : null };
        return await (await admin).SubmitAsync("/admin/media", "media-upload", values, ("File", fileName, data));
    }

    private int FilesOnDisk() => Directory.Exists(factory.MediaFolder) ? Directory.GetFiles(factory.MediaFolder).Length : 0;

    private async Task<int> RowCountAsync()
    {
        await using var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        return await db.Media.CountAsync();
    }

    [Fact]
    public async Task An_accepted_photo_yields_webp_derivatives_no_wider_than_the_original_that_are_served_with_long_cache_headers()
    {
        var response = await UploadAsync(TestImages.Make(3000, 2000), "porch.jpg", "A wide front porch with two chairs.");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        await using var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        var media = await db.Media.OrderByDescending(m => m.Id).FirstAsync(m => m.Alt == "A wide front porch with two chairs.");
        Assert.Equal((3000, 2000), (media.Width, media.Height));
        Assert.Matches("^[0-9a-f]{32}$", media.FileName);
        Assert.False(media.IsDecorative);

        var files = Directory.GetFiles(factory.MediaFolder, media.FileName + "-*.webp").Select(Path.GetFileName).Order().ToList();
        Assert.Equal(new[] { 1200, 1600, 2000, 480, 800 }.Select(w => $"{media.FileName}-{w}.webp").Order(), files);
        Assert.Empty(Directory.GetFiles(factory.MediaFolder, "*.tmp"));
        Assert.DoesNotContain(Directory.GetFiles(factory.MediaFolder), f => f.EndsWith(".jpg") || f.EndsWith(".jpeg")); // the original is not kept

        var client = factory.CreateSiteClient();
        var served = await client.GetAsync($"/media/{media.FileName}-800.webp");
        Assert.Equal(HttpStatusCode.OK, served.StatusCode);
        Assert.Equal("image/webp", served.Content.Headers.ContentType!.MediaType);
        Assert.Contains("max-age=31536000", served.Headers.CacheControl!.ToString());
        Assert.Contains("immutable", served.Headers.CacheControl.ToString());
        Assert.Equal("nosniff", served.Headers.GetValues("X-Content-Type-Options").Single());
        using var decoded = SKBitmap.Decode(await served.Content.ReadAsByteArrayAsync());
        Assert.Equal((800, 533), (decoded.Width, decoded.Height));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/media/{media.FileName}-3000.webp")).StatusCode); // never upscaled
    }

    [Fact]
    public async Task A_small_photo_is_stored_at_its_own_size_only()
    {
        await UploadAsync(TestImages.Make(300, 200, SKEncodedImageFormat.Png), "small.png", "A small photograph of a doorway.");
        await using var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        var media = await db.Media.FirstAsync(m => m.Alt == "A small photograph of a doorway.");
        Assert.Equal(["300"], Directory.GetFiles(factory.MediaFolder, media.FileName + "-*.webp").Select(f => Path.GetFileNameWithoutExtension(f).Split('-')[1]));
    }

    [Fact]
    public async Task Non_images_are_rejected_with_a_reason_and_nothing_is_stored()
    {
        int files = FilesOnDisk(), rows = await RowCountAsync();
        foreach (var (name, data) in new[] { ("note.jpg", "just some text"u8.ToArray()), ("vector.png", "<svg xmlns='http://www.w3.org/2000/svg'/>"u8.ToArray()), ("anim.gif", "GIF89a\x01\0\x01\0"u8.ToArray()), ("empty.jpg", Array.Empty<byte>()) })
        {
            var response = await UploadAsync(data, name, "Some description");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var text = (await AdminSession.ParseAsync(response)).QuerySelector(".error-summary")!.TextContent;
            Assert.True(text.Contains("not a JPEG, PNG or WebP") || text.Contains("Choose a photograph"), name + ": " + text);
        }
        Assert.Equal((files, rows), (FilesOnDisk(), await RowCountAsync()));
    }

    [Fact]
    public async Task A_file_over_15_MB_is_rejected()
    {
        int files = FilesOnDisk(), rows = await RowCountAsync();
        var big = new byte[(15 * 1024 * 1024) + 1];
        big[0] = 0xFF; big[1] = 0xD8; big[2] = 0xFF;
        var response = await UploadAsync(big, "huge.jpg", "Too big");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("larger than 15 MB", await response.Content.ReadAsStringAsync());
        Assert.Equal((files, rows), (FilesOnDisk(), await RowCountAsync()));
    }

    [Fact]
    public async Task Saving_without_alt_text_or_the_decorative_tick_is_refused()
    {
        int files = FilesOnDisk(), rows = await RowCountAsync();
        var response = await UploadAsync(TestImages.Make(900, 600), "noalt.jpg", alt: "");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = await AdminSession.ParseAsync(response);
        Assert.Contains("tick \"decorative\"", doc.QuerySelector(".error-summary")!.TextContent);
        Assert.Equal("true", doc.QuerySelector("#Alt")!.GetAttribute("aria-invalid"));
        Assert.Equal((files, rows), (FilesOnDisk(), await RowCountAsync()));

        var decorative = await UploadAsync(TestImages.Make(900, 600), "decor.jpg", alt: "ignored when decorative", decorative: true);
        Assert.Equal(HttpStatusCode.Redirect, decorative.StatusCode);
        await using var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        var media = await db.Media.OrderByDescending(m => m.Id).FirstAsync();
        Assert.True(media.IsDecorative);
        Assert.Equal("", media.Alt);
    }

    [Theory]
    [InlineData("/media/..%2F..%2Fappsettings.json")]
    [InlineData("/media/..\\appsettings.json")]
    [InlineData("/media/notahex-480.webp")]
    [InlineData("/media/00000000000000000000000000000000-480.webp")]
    [InlineData("/media/00000000000000000000000000000000-480.webp.tmp")]
    public async Task Media_names_that_could_not_have_been_written_by_the_store_are_404(string path)
    {
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task With_a_hero_photograph_the_page_is_split_with_srcset_and_dimensions_and_with_none_it_is_text_only()
    {
        var session = await admin;
        var plain = await factory.GetDocAsync("/buy");
        Assert.NotNull(plain.QuerySelector(".hero--text"));
        Assert.Empty(plain.QuerySelectorAll(".hero img"));

        await UploadAsync(TestImages.Make(1000, 700), "hero.jpg", "A bright kitchen with a window over the sink.");
        await using var db = await factory.Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        var media = await db.Media.FirstAsync(m => m.Alt == "A bright kitchen with a window over the sink.");

        var set = await session.SubmitAsync("/admin/pages/buy", "page", new() { ["HeroMediaId"] = media.Id.ToString() });
        Assert.Equal(HttpStatusCode.Redirect, set.StatusCode);

        var split = await factory.GetDocAsync("/buy");
        Assert.NotNull(split.QuerySelector(".hero--photo"));
        Assert.Null(split.QuerySelector(".hero--text"));
        var img = split.QuerySelector("img.hero-image")!;
        Assert.Equal("A bright kitchen with a window over the sink.", img.GetAttribute("alt"));
        Assert.Equal($"/media/{media.FileName}-1000.webp", img.GetAttribute("src"));
        Assert.Equal("1000", img.GetAttribute("width"));
        Assert.Equal("700", img.GetAttribute("height"));
        var widths = img.GetAttribute("srcset")!.Split(',', StringSplitOptions.TrimEntries).Select(e => int.Parse(e.Split(' ')[1].TrimEnd('w'))).ToList();
        Assert.Equal([480, 800, 1000], widths);
        Assert.All(widths, w => Assert.True(w <= 1000));
        Assert.NotNull(img.GetAttribute("sizes"));
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateSiteClient().GetAsync(img.GetAttribute("src")!)).StatusCode);
        Assert.Single(split.QuerySelectorAll("h1"));

        // Other pages are untouched.
        Assert.NotNull((await factory.GetDocAsync("/sell")).QuerySelector(".hero--text"));

        // A decorative photograph gets an empty alt.
        await session.SubmitAsync($"/admin/media/{media.Id}", "media-edit", new() { ["Alt"] = "", ["IsDecorative"] = "on" });
        Assert.Equal("", (await factory.GetDocAsync("/buy")).QuerySelector("img.hero-image")!.GetAttribute("alt"));

        // Deleting the photograph (after the confirmation page) returns the page to the text-only hero and removes the files.
        var confirm = await session.GetDocAsync($"/admin/media/{media.Id}/delete");
        Assert.Contains("buy", confirm.QuerySelector("main")!.TextContent);
        var deleted = await session.SubmitAsync($"/admin/media/{media.Id}/delete", "media-delete", []);
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        Assert.Empty(Directory.GetFiles(factory.MediaFolder, media.FileName + "-*"));
        var text = await factory.GetDocAsync("/buy");
        Assert.NotNull(text.QuerySelector(".hero--text"));
        Assert.Empty(text.QuerySelectorAll("img.hero-image"));
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync($"/media/{media.FileName}-800.webp")).StatusCode);
    }

    [Fact]
    public async Task A_page_cannot_be_given_a_hero_photograph_that_does_not_exist()
    {
        var response = await (await admin).SubmitAsync("/admin/pages/sell", "page", new() { ["HeroMediaId"] = "999999" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Choose one of the uploaded photographs", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Uploaded_photographs_are_listed_with_their_alt_text()
    {
        await UploadAsync(TestImages.Make(700, 500), "listed.jpg", "A listed photograph of a bayou.");
        var doc = await (await admin).GetDocAsync("/admin/media");
        Assert.Contains(doc.QuerySelectorAll(".media-grid li"), li => li.TextContent.Contains("A listed photograph of a bayou."));
        var thumb = doc.QuerySelectorAll(".media-grid img").First(i => i.GetAttribute("alt") == "A listed photograph of a bayou.");
        Assert.NotNull(thumb.GetAttribute("width"));
        Assert.NotNull(thumb.GetAttribute("height"));
    }
}
