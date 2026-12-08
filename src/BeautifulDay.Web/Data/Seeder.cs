using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Web.Data;

/// <summary>
/// Inserts missing rows only; never overwrites an edited value. Copy is the handoff spec's (sections 6 and 10).
/// </summary>
public static class Seeder
{
    private static readonly (string Key, string Title, string Description)[] Pages =
    [
        ("home", "Beautiful Day Realty | Houma & South Louisiana Real Estate", "Buy, sell or relocate with personal guidance from Beautiful Day Realty in Houma, Louisiana."),
        ("buy", "Buying a Home in Houma | Beautiful Day Realty", "Explore the homebuying process in South Louisiana with local guidance and access to property search."),
        ("sell", "Sell Your Home in Houma | Beautiful Day Realty", "Get thoughtful guidance on preparing, pricing and selling your South Louisiana home."),
        ("relocate", "Relocating to South Louisiana | Beautiful Day Realty", "Plan your move to Houma, Thibodaux and nearby communities with practical local resources."),
        ("rentals", "Vacation & Short-Term Rentals | Beautiful Day Realty", "Ask Beautiful Day Realty about vacation and short-term rental options in South Louisiana."),
        ("our-team", "Meet Our Team | Beautiful Day Realty", "Meet Karly Rodrigue, Angela Fanguy and Sarah Smith at Beautiful Day Realty in Houma."),
        ("communities", "Explore South Louisiana Communities | Beautiful Day Realty", "Discover Houma, Bayou Cane, Thibodaux, West End and nearby South Louisiana communities."),
        ("guides", "South Louisiana Real Estate Guides | Beautiful Day Realty", "Practical guides to flood insurance, hurricane preparation, relocation and living in South Louisiana."),
        ("home-valuation", "Request a Home Valuation | Beautiful Day Realty", "Tell us about your property. We can discuss comparable sales and the factors that influence its potential market value. This is not an appraisal."),
        ("showing", "Request a Showing | Beautiful Day Realty", "Share the property you are interested in and your preferred times. A request is not a confirmed appointment."),
        ("relocation-guide", "Request a Relocation Guide | Beautiful Day Realty", "Tell us a little about your plans and request our relocation resources."),
        ("contact", "Contact Beautiful Day Realty | Beautiful Day Realty", "Whether you are ready to move or just exploring your options, we would love to hear from you."),
        ("privacy", "Privacy Policy | Beautiful Day Realty", "Learn how Beautiful Day Realty handles website inquiries and personal information."),
        ("accessibility", "Accessibility | Beautiful Day Realty", "Learn about our accessibility commitment and how to report a website barrier."),
    ];

    // home.* is spec section 6 verbatim. notfound.* and error.* are functional text (no spec copy exists); see the S1 report.
    private static readonly (string Key, string Text)[] Blocks =
    [
        ("home.1.headline", "Every beautiful day begins with home."),
        ("home.1.body", "Buying, selling or starting a new chapter in South Louisiana? Beautiful Day Realty brings local knowledge and personal guidance to every step of your move."),
        ("home.9.headline", "Let’s talk about what comes next."),
        ("home.9.body", "You don’t have to have everything figured out. Start with a conversation."),
        ("notfound.headline", "Page not found"),
        ("notfound.body", "Sorry, the page you are looking for does not exist."),
        ("error.headline", "Something went wrong"),
        ("error.body", "An error occurred while processing your request."),
    ];

    public static async Task MigrateAndSeedAsync(IServiceProvider services, IConfiguration config)
    {
        await using var scope = services.CreateAsyncScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<SiteDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.MigrateAsync();
        await SeedAsync(db, config["Search:DefaultBaseUrl"] ?? "");
    }

    public static async Task SeedAsync(SiteDbContext db, string searchDefaultBaseUrl)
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
        foreach (var (key, title, description) in Pages)
        {
            if (!pageKeys.Contains(key))
            {
                db.SitePages.Add(new SitePage { Key = key, Title = title, MetaDescription = description, Published = true });
            }
        }

        var blockKeys = (await db.ContentBlocks.Select(c => c.Key).ToListAsync()).ToHashSet();
        foreach (var (key, text) in Blocks)
        {
            if (!blockKeys.Contains(key))
            {
                db.ContentBlocks.Add(new ContentBlock { Key = key, Text = text });
            }
        }

        await db.SaveChangesAsync();
    }
}
