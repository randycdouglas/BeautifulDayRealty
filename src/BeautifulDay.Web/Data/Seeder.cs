using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Web.Data;

/// <summary>
/// Inserts missing rows only; never overwrites an edited value. Copy is the handoff spec's (sections 6 and 10).
/// </summary>
public static class Seeder
{
    private static readonly (string Key, string Title, string Description, bool Published)[] Pages =
    [
        ("home", "Beautiful Day Realty | Houma & South Louisiana Real Estate", "Buy, sell or relocate with personal guidance from Beautiful Day Realty in Houma, Louisiana.", true),
        ("buy", "Buying a Home in Houma | Beautiful Day Realty", "Explore the homebuying process in South Louisiana with local guidance and access to property search.", true),
        ("sell", "Sell Your Home in Houma | Beautiful Day Realty", "Get thoughtful guidance on preparing, pricing and selling your South Louisiana home.", true),
        ("relocate", "Relocating to South Louisiana | Beautiful Day Realty", "Plan your move to Houma, Thibodaux and nearby communities with practical local resources.", true),
        ("rentals", "Vacation & Short-Term Rentals | Beautiful Day Realty", "Ask Beautiful Day Realty about vacation and short-term rental options in South Louisiana.", true),
        ("our-team", "Meet Our Team | Beautiful Day Realty", "Meet Karly Rodrigue, Angela Fanguy and Sarah Smith at Beautiful Day Realty in Houma.", true),
        ("communities", "Explore South Louisiana Communities | Beautiful Day Realty", "Discover Houma, Bayou Cane, Thibodaux, West End and nearby South Louisiana communities.", true),
        ("guides", "South Louisiana Real Estate Guides | Beautiful Day Realty", "Practical guides to flood insurance, hurricane preparation, relocation and living in South Louisiana.", true),
        ("home-valuation", "Request a Home Valuation | Beautiful Day Realty", "Tell us about your property. We can discuss comparable sales and the factors that influence its potential market value. This is not an appraisal.", true),
        ("showing", "Request a Showing | Beautiful Day Realty", "Share the property you are interested in and your preferred times. A request is not a confirmed appointment.", true),
        ("relocation-guide", "Request a Relocation Guide | Beautiful Day Realty", "Tell us a little about your plans and request our relocation resources.", true),
        ("contact", "Contact Beautiful Day Realty | Beautiful Day Realty", "Whether you are ready to move or just exploring your options, we would love to hear from you.", true),
        ("privacy", "Privacy Policy | Beautiful Day Realty", "Learn how Beautiful Day Realty handles website inquiries and personal information.", true),
        ("accessibility", "Accessibility | Beautiful Day Realty", "Learn about our accessibility commitment and how to report a website barrier.", true),
        ("community-houma", "Houma Real Estate & Community Guide | Beautiful Day Realty", "Explore Houma, Louisiana, with practical homebuying and relocation guidance from Beautiful Day Realty.", true),
        ("community-bayou-cane", "Bayou Cane Real Estate & Community Guide | Beautiful Day Realty", "Explore Bayou Cane, Louisiana, with practical homebuying and relocation guidance from Beautiful Day Realty.", true),
        ("community-thibodaux", "Thibodaux Real Estate & Community Guide | Beautiful Day Realty", "Explore Thibodaux, Louisiana, with practical homebuying and relocation guidance from Beautiful Day Realty.", true),
        ("community-west-end", "West End Real Estate & Community Guide | Beautiful Day Realty", "Explore the West End area with practical homebuying and relocation guidance from Beautiful Day Realty.", false),
        ("guide-flood-zones-insurance", "Flood zones and insurance in South Louisiana | Beautiful Day Realty", "Understand flood maps and insurance questions before buying.", false),
        ("guide-hurricane-preparedness", "Preparing your home for hurricane season | Beautiful Day Realty", "Plan ahead for storm season and protect important records.", false),
        ("guide-waterfront-living", "What to know about bayou and waterfront living | Beautiful Day Realty", "Explore the practical considerations of owning waterfront property.", false),
        ("guide-schools", "Finding school information in Terrebonne and Lafourche | Beautiful Day Realty", "Find official school information and verify attendance boundaries.", false),
        ("guide-jobs", "Working in South Louisiana | Beautiful Day Realty", "Explore local employment resources and commute considerations.", false),
        ("guide-culture-food", "Discover South Louisiana food, culture and festivals | Beautiful Day Realty", "Explore the traditions and local experiences that make South Louisiana distinctive.", false),
    ];

    /// <summary>The embedded seed copy (<c>Data/Seed/content.json</c>): spec section 6 verbatim, plus functional text for 404 and error pages.</summary>
    public sealed record SeedFaq(string PageKey, string Question, string Answer);
    public sealed record SeedContent(Dictionary<string, string> Blocks, List<SeedFaq> Faqs);

    public static SeedContent LoadContent()
    {
        using var stream = typeof(Seeder).Assembly.GetManifestResourceStream("BeautifulDay.Web.Data.Seed.content.json")
            ?? throw new InvalidOperationException("content.json is not embedded.");
        return System.Text.Json.JsonSerializer.Deserialize<SeedContent>(stream, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("content.json is empty.");
    }

    public const string FaqSetName = "faq-1";

    public const string AgentSetName = "agents-1";

    /// <summary>One entry of the handoff's <c>agents.json</c>. <c>bio</c> and <c>photo</c> are present in the file but never imported (S4 T-2).</summary>
    public sealed record SeedAgent(string Slug, string Name, string Role, string? PhoneCandidate, List<string>? Areas, string? Email, bool Approved, bool PhoneVerified);

    public static List<SeedAgent> LoadAgents()
    {
        using var stream = typeof(Seeder).Assembly.GetManifestResourceStream("BeautifulDay.Web.Data.Seed.agents.json")
            ?? throw new InvalidOperationException("agents.json is not embedded.");
        return System.Text.Json.JsonSerializer.Deserialize<List<SeedAgent>>(stream, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("agents.json is empty.");
    }

    public sealed record ContentChange(string Key, string From, string? To = null, bool Delete = false);
    public sealed record ContentUpdateSet(string Id, List<ContentChange> Changes);
    public sealed record ContentUpdates(List<ContentUpdateSet> Sets);

    /// <summary>The ordered content update sets (<c>Data/Seed/content-updates.json</c>, V1.9).</summary>
    public static ContentUpdates LoadUpdates()
    {
        using var stream = typeof(Seeder).Assembly.GetManifestResourceStream("BeautifulDay.Web.Data.Seed.content-updates.json")
            ?? throw new InvalidOperationException("content-updates.json is not embedded.");
        return System.Text.Json.JsonSerializer.Deserialize<ContentUpdates>(stream, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("content-updates.json is empty.");
    }

    /// <summary>Development only: applies migrations, then seeds. Any other environment gets its schema from the imported script (D1.1).</summary>
    public static async Task MigrateAndSeedAsync(IServiceProvider services, IConfiguration config)
    {
        if (!services.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            throw new InvalidOperationException("Migrate() is called in Development only.");
        }
        await using var scope = services.CreateAsyncScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<SiteDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.MigrateAsync();
        await SeedAsync(db, config["Search:DefaultBaseUrl"] ?? "", logger: scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger(typeof(Seeder)));
        await PhotoSeeder.SeedAsync(scope.ServiceProvider);
    }

    /// <summary>Seeds an already-migrated database (every environment).</summary>
    public static async Task SeedAsync(IServiceProvider services, IConfiguration config)
    {
        await using var scope = services.CreateAsyncScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<SiteDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        await SeedAsync(db, config["Search:DefaultBaseUrl"] ?? "", logger: scope.ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger(typeof(Seeder)));
        await PhotoSeeder.SeedAsync(scope.ServiceProvider);
    }

    /// <summary>
    /// Insert-missing-only (D1.1). Keyed rows are inserted when their key is absent and never touched otherwise.
    /// List sets are offered once: when no <see cref="SeedSet"/> row has the set's name, rows go in only if the table is empty,
    /// and the SeedSet row is recorded in the same save. One save is one transaction.
    /// </summary>
    public static async Task SeedAsync(SiteDbContext db, string searchDefaultBaseUrl, SeedContent? content = null, ILogger? logger = null, ContentUpdates? updates = null)
    {
        if (!await db.SiteSettings.AnyAsync())
        {
            db.SiteSettings.Add(new SiteSettings
            {
                LegalName = "Beautiful Day Realty, LLC",
                DisplayName = "Beautiful Day Realty",
                Tagline = "Every beautiful day begins with home.",
                Street = "210 Edith St",
                City = "Houma",
                State = "LA",
                Postal = "70360",
                AreasServedText = "Terrebonne Parish\nLafourche Parish",
                EqualHousingText = "Equal Housing Opportunity",
                SearchBaseUrl = searchDefaultBaseUrl.Trim(),
            });
        }

        var pageKeys = (await db.SitePages.Select(p => p.Key).ToListAsync()).ToHashSet();
        foreach (var (key, title, description, published) in Pages)
        {
            if (!pageKeys.Contains(key))
            {
                db.SitePages.Add(new SitePage { Key = key, Title = title, MetaDescription = description, Published = published });
            }
        }

        var seed = content ?? LoadContent();
        var blockKeys = (await db.ContentBlocks.Select(c => c.Key).ToListAsync()).ToHashSet();
        foreach (var (key, text) in seed.Blocks)
        {
            if (!blockKeys.Contains(key))
            {
                db.ContentBlocks.Add(new ContentBlock { Key = key, Text = text });
            }
        }

        if (!await db.SeedSets.AnyAsync(s => s.Name == FaqSetName))
        {
            if (!await db.Faqs.AnyAsync())
            {
                var order = 0;
                foreach (var faq in seed.Faqs)
                {
                    db.Faqs.Add(new Faq { PageKey = faq.PageKey, Question = faq.Question, Answer = faq.Answer, SortOrder = order++, Published = true });
                }
            }
            db.SeedSets.Add(new SeedSet { Name = FaqSetName, AppliedUtc = DateTime.UtcNow });
        }

        // agents-1 (S4): the three team rows, once, only into an empty table. Never approved by the seeder (T-5); bios and photos are not imported (T-2).
        if (!await db.SeedSets.AnyAsync(s => s.Name == AgentSetName))
        {
            if (!await db.Agents.AnyAsync())
            {
                var order = 10;
                foreach (var agent in LoadAgents())
                {
                    db.Agents.Add(new Agent
                    {
                        Slug = agent.Slug, Name = agent.Name, Role = agent.Role,
                        AreasText = string.Join('\n', agent.Areas ?? []),
                        Phone = agent.PhoneCandidate ?? "", PhoneVerified = agent.PhoneVerified && !string.IsNullOrWhiteSpace(agent.PhoneCandidate),
                        Email = agent.Email ?? "",
                        IsBroker = agent.Slug == "karly-rodrigue",
                        SortOrder = order,
                        Approved = false,
                        MetaDescription = $"Meet {agent.Name} at Beautiful Day Realty in Houma, Louisiana, and discuss your next real estate move.",
                    });
                    order += 10;
                }
            }
            db.SeedSets.Add(new SeedSet { Name = AgentSetName, AppliedUtc = DateTime.UtcNow });
        }

        await ApplyContentUpdatesAsync(db, updates ?? LoadUpdates());
        await ApplySettingsDraftsAsync(db);
        await ApplyStarterFaqsAsync(db, seed);
        await ApplyAltFixesAsync(db);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            // A second instance starting at the same moment won the race; its rows are the same rows.
            logger?.LogWarning("Seed skipped: another instance inserted the same rows first.");
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>
    /// Content update sets (V-12): for each set whose id has no <see cref="SeedSet"/> row, every change applies only where the stored text
    /// still equals the old seeded text (<c>from</c>), so an editor's wording is never overwritten or deleted; then the set is recorded.
    /// Staged on the context; the caller's save commits it together with the rest of the seed.
    /// </summary>
    private static async Task ApplyContentUpdatesAsync(SiteDbContext db, ContentUpdates updates)
    {
        foreach (var set in updates.Sets)
        {
            if (await db.SeedSets.AnyAsync(s => s.Name == set.Id) || db.SeedSets.Local.Any(s => s.Name == set.Id)) continue;
            foreach (var change in set.Changes)
            {
                var block = await db.ContentBlocks.FirstOrDefaultAsync(c => c.Key == change.Key);
                if (block is null || block.Text != change.From) continue;
                if (change.Delete) db.ContentBlocks.Remove(block);
                else if (change.To is not null) block.Text = change.To;
            }
            db.SeedSets.Add(new SeedSet { Name = set.Id, AppliedUtc = DateTime.UtcNow });
        }
    }

    /// <summary>Name of the set that fills blank broker-supplied settings with draft wording, once.</summary>
    public const string SettingsDraftSetName = "settings-drafts-1";

    /// <summary>Draft license line offered to the broker; she edits it in admin Settings.</summary>
    public const string DraftLicenseText = "Beautiful Day Realty, LLC is a real estate brokerage licensed by the Louisiana Real Estate Commission. Karly Rodrigue, Broker.";

    /// <summary>Fills blank broker-supplied settings with draft wording once; a value the broker has typed is never replaced.</summary>
    private static async Task ApplySettingsDraftsAsync(SiteDbContext db)
    {
        if (await db.SeedSets.AnyAsync(s => s.Name == SettingsDraftSetName) || db.SeedSets.Local.Any(s => s.Name == SettingsDraftSetName)) return;
        // A brand-new database keeps its blanks; drafts go only to a site that already has settings.
        var fresh = db.SiteSettings.Local.Any(s => db.Entry(s).State == EntityState.Added);
        var settings = fresh ? null : await db.SiteSettings.FirstOrDefaultAsync();
        if (settings is not null && string.IsNullOrWhiteSpace(settings.LicenseText)) settings.LicenseText = DraftLicenseText;
        db.SeedSets.Add(new SeedSet { Name = SettingsDraftSetName, AppliedUtc = DateTime.UtcNow });
    }

    /// <summary>One-time fix of British spellings in photo descriptions already stored ("two-storey" becomes "two-story").</summary>
    private static async Task ApplyAltFixesAsync(SiteDbContext db)
    {
        const string setName = "alt-fixes-1";
        if (await db.SeedSets.AnyAsync(s => s.Name == setName) || db.SeedSets.Local.Any(s => s.Name == setName)) return;
        foreach (var media in await db.Media.Where(m => m.Alt.Contains("storey")).ToListAsync())
        {
            media.Alt = media.Alt.Replace("storey", "story");
        }
        db.SeedSets.Add(new SeedSet { Name = setName, AppliedUtc = DateTime.UtcNow });
    }

    /// <summary>Starter questions for pages that have none yet (set faq-2): a page that already has any question, published or not, is left alone.</summary>
    private static async Task ApplyStarterFaqsAsync(SiteDbContext db, SeedContent seed)
    {
        const string setName = "faq-2";
        if (await db.SeedSets.AnyAsync(s => s.Name == setName) || db.SeedSets.Local.Any(s => s.Name == setName)) return;
        var pagesWithQuestions = (await db.Faqs.Select(f => f.PageKey).Distinct().ToListAsync())
            .Concat(db.Faqs.Local.Select(f => f.PageKey)).ToHashSet();
        foreach (var group in seed.Faqs.GroupBy(f => f.PageKey).Where(g => !pagesWithQuestions.Contains(g.Key)))
        {
            var order = 0;
            foreach (var faq in group)
            {
                db.Faqs.Add(new Faq { PageKey = faq.PageKey, Question = faq.Question, Answer = faq.Answer, SortOrder = order++, Published = true });
            }
        }
        db.SeedSets.Add(new SeedSet { Name = setName, AppliedUtc = DateTime.UtcNow });
    }
}
