using Microsoft.Extensions.DependencyInjection;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Tests;

public sealed class SeedingTests : IDisposable
{
    private readonly TestDatabase database = new();

    public void Dispose() => database.Dispose();

    private static async Task<string> SnapshotAsync(SiteDbContext db)
    {
        var settings = await db.SiteSettings.AsNoTracking().OrderBy(s => s.Id).ToListAsync();
        var pages = await db.SitePages.AsNoTracking().OrderBy(p => p.Key).ToListAsync();
        var blocks = await db.ContentBlocks.AsNoTracking().OrderBy(b => b.Key).ToListAsync();
        var faqs = await db.Faqs.AsNoTracking().OrderBy(f => f.Id).ToListAsync();
        var sets = await db.SeedSets.AsNoTracking().OrderBy(s => s.Name).ToListAsync();
        static string J(IEnumerable<string> rows) => string.Join("\n", rows);
        return string.Join("\n",
            J(settings.Select(s => $"S|{s.LegalName}|{s.DisplayName}|{s.Tagline}|{s.Street}|{s.City}|{s.Postal}|{s.SearchBaseUrl}")),
            J(pages.Select(p => $"P|{p.Key}|{p.Title}|{p.MetaDescription}|{p.Published}")),
            J(blocks.Select(b => $"B|{b.Key}|{b.Text}")),
            J(faqs.Select(f => $"F|{f.PageKey}|{f.Question}|{f.Answer}|{f.Published}")),
            J(sets.Select(s => $"X|{s.Name}")));
    }

    [Fact]
    public async Task Running_the_seed_twice_changes_nothing()
    {
        await using var db = database.Open();
        await Seeder.SeedAsync(db, "https://search.example.test");
        var first = await SnapshotAsync(db);
        Assert.Contains("S|", first);
        Assert.Contains("X|faq-1", first);
        await using var again = database.Open();
        await Seeder.SeedAsync(again, "https://elsewhere.example.test");
        Assert.Equal(first, await SnapshotAsync(again));
    }

    [Fact]
    public async Task Edited_blanked_and_unpublished_rows_stay_as_edited()
    {
        await using (var db = database.Open())
        {
            await Seeder.SeedAsync(db, "https://search.example.test");
            var blocks = await db.ContentBlocks.OrderBy(b => b.Key).Take(2).ToListAsync();
            blocks[0].Text = "Edited text";
            blocks[1].Text = "";
            (await db.SitePages.SingleAsync(p => p.Key == "buy")).Title = "Edited title";
            (await db.SitePages.SingleAsync(p => p.Key == "sell")).Published = false;
            (await db.SiteSettings.SingleAsync()).Tagline = "Edited tagline";
            (await db.SiteSettings.SingleAsync()).SearchBaseUrl = "";
            await db.SaveChangesAsync();
        }

        await using var again = database.Open();
        var before = await SnapshotAsync(again);
        await Seeder.SeedAsync(again, "https://search.example.test");
        Assert.Equal(before, await SnapshotAsync(again));
        Assert.Equal("", (await again.SiteSettings.SingleAsync()).SearchBaseUrl);
        Assert.False((await again.SitePages.SingleAsync(p => p.Key == "sell")).Published);
        Assert.Equal("Edited title", (await again.SitePages.SingleAsync(p => p.Key == "buy")).Title);
    }

    [Fact]
    public async Task After_every_faq_is_deleted_a_further_run_inserts_none()
    {
        await using var db = database.Open();
        await Seeder.SeedAsync(db, "");
        Assert.NotEmpty(db.Faqs);
        db.Faqs.RemoveRange(db.Faqs);
        await db.SaveChangesAsync();

        await using var again = database.Open();
        await Seeder.SeedAsync(again, "");
        Assert.Empty(again.Faqs);
    }

    [Fact]
    public async Task A_database_with_faqs_and_no_seed_set_row_gets_none_and_records_faq_1()
    {
        await using var db = database.Open();
        db.Faqs.Add(new Faq { PageKey = "sell", Question = "Existing?", Answer = "Yes.", SortOrder = 0, Published = true });
        await db.SaveChangesAsync();

        await Seeder.SeedAsync(db, "");
        var faq = Assert.Single(db.Faqs, f => f.PageKey == "sell"); // faq-2 leaves a page that already has a question alone
        Assert.Equal("Existing?", faq.Question);
        foreach (var page in new[] { "buy", "relocate", "rentals" }) Assert.Equal(3, db.Faqs.Count(f => f.PageKey == page));
        Assert.Contains(db.SeedSets, s => s.Name == Seeder.FaqSetName);
    }

    [Fact]
    public async Task A_block_key_added_to_the_seed_later_is_inserted_without_touching_existing_rows()
    {
        var original = new Seeder.SeedContent(new() { ["a.one"] = "One", ["a.two"] = "Two" }, []);
        await using var db = database.Open();
        await Seeder.SeedAsync(db, "", original);
        (await db.ContentBlocks.SingleAsync(b => b.Key == "a.one")).Text = "Edited";
        await db.SaveChangesAsync();

        var grown = new Seeder.SeedContent(new() { ["a.one"] = "One", ["a.two"] = "Changed in code", ["a.three"] = "Three" }, []);
        await using var again = database.Open();
        await Seeder.SeedAsync(again, "", grown);
        var blocks = await again.ContentBlocks.AsNoTracking().Where(b => b.Key.StartsWith("a.")).ToDictionaryAsync(b => b.Key, b => b.Text);
        Assert.Equal("Edited", blocks["a.one"]);
        Assert.Equal("Two", blocks["a.two"]);
        Assert.Equal("Three", blocks["a.three"]);
    }

    [Fact]
    public async Task Migrate_refuses_to_run_outside_development()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection()
            .AddSingleton<Microsoft.Extensions.Hosting.IHostEnvironment>(new FakeEnvironment("Production"))
            .BuildServiceProvider();
        var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Seeder.MigrateAndSeedAsync(services, config));
    }

    private sealed class FakeEnvironment(string name) : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = "";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
