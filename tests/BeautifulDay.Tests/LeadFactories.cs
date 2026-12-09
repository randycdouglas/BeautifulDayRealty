using AngleSharp.Html.Dom;
using BeautifulDay.Web.Common.Email;
using BeautifulDay.Web.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BeautifulDay.Tests;

/// <summary>A clock the tests move by hand; the 3-second and 2-hour form rules need it.</summary>
public sealed class TestClock : TimeProvider
{
    private DateTimeOffset now = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => now;
    public void Advance(TimeSpan by) => now += by;
    public void Set(DateTimeOffset value) => now = value;
}

/// <summary>Records what would be sent; can be told to fail.</summary>
public sealed class RecordingSender : IEmailSender
{
    public List<EmailMessage> Sent { get; } = [];
    public bool Fail { get; set; }

    public Task SendAsync(EmailMessage message, CancellationToken ct)
    {
        if (Fail) throw new InvalidOperationException("The mail server said no.");
        Sent.Add(message);
        return Task.CompletedTask;
    }
}

/// <summary>The site with lead capture on, a hand-moved clock, a recording mail sender and the outbox worker off (tests drain by hand). Mail is not configured.</summary>
public class LeadSiteFactory : SiteFactory
{
    public TestClock Clock { get; } = new();
    public RecordingSender Sender { get; } = new();

    protected virtual Dictionary<string, string> Extra => new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("LeadCapture:Worker:Enabled", "false");
        builder.UseSetting("LeadCapture:RateLimit:Permits", "1000");
        foreach (var (key, value) in Extra) builder.UseSetting(key, value);
        builder.ConfigureServices(s =>
        {
            s.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
            s.Replace(ServiceDescriptor.Singleton<IEmailSender>(Sender));
        });
    }

    public async Task<T> WithDbAsync<T>(Func<SiteDbContext, Task<T>> work)
    {
        await using var db = await Services.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContextAsync();
        return await work(db);
    }

    public Task<List<Lead>> LeadsNamedAsync(string name) =>
        WithDbAsync(db => db.Leads.AsNoTracking().Include(l => l.Outbox).Include(l => l.Agent).Where(l => l.Name == name).ToListAsync());

    public Task<Lead> AddLeadAsync(Action<Lead> shape) => WithDbAsync(async db =>
    {
        var lead = new Lead { SubmissionId = Guid.NewGuid(), Kind = LeadKind.Contact, Name = "Seeded " + Guid.NewGuid().ToString("N")[..8], SourcePath = "/contact" };
        shape(lead);
        db.Leads.Add(lead);
        await db.SaveChangesAsync();
        return lead;
    });

    public Task<DrainResult> DrainAsync() => Services.GetRequiredService<OutboxDrainer>().DrainAsync(50);

    /// <summary>Reads the page, lets the visitor "fill the form" for <paramref name="seconds"/>, then posts it like a browser.</summary>
    public async Task<HttpResponseMessage> PostFormAsync(AdminSession session, string path, string formName, Dictionary<string, string?> values, double seconds = 5)
    {
        var doc = await session.GetDocAsync(path);
        Clock.Advance(TimeSpan.FromSeconds(seconds));
        var form = doc.QuerySelectorAll("form").OfType<IHtmlFormElement>()
            .Single(f => f.QuerySelector("input[name=_handler]")?.GetAttribute("value") == formName);
        return await session.PostFormAsync(form, path, values);
    }
}

/// <summary>Mail configured (the recording sender stands in for the server), a notification address set by tests.</summary>
public class MailOnLeadSiteFactory : LeadSiteFactory
{
    protected override Dictionary<string, string> Extra => new() { ["Email:Host"] = "smtp.example.test", ["Email:From"] = "info@example.test" };
}

/// <summary>A tiny rate limit: 3 posts per window.</summary>
public sealed class RateLimitedLeadSiteFactory : LeadSiteFactory
{
    protected override Dictionary<string, string> Extra => new() { ["LeadCapture:RateLimit:Permits"] = "3", ["LeadCapture:RateLimit:WindowMinutes"] = "10" };
}

/// <summary>Saving a lead throws while <see cref="FailLeadSaves"/> is set.</summary>
public sealed class FailingSaveLeadSiteFactory : LeadSiteFactory
{
    public static volatile bool FailLeadSaves;

    private sealed class FailingSaveInterceptor : Microsoft.EntityFrameworkCore.Diagnostics.SaveChangesInterceptor
    {
        public override ValueTask<Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int>> SavingChangesAsync(
            Microsoft.EntityFrameworkCore.Diagnostics.DbContextEventData eventData, Microsoft.EntityFrameworkCore.Diagnostics.InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (FailLeadSaves && eventData.Context!.ChangeTracker.Entries<Lead>().Any(e => e.State == EntityState.Added))
            {
                throw new InvalidOperationException("The database is unavailable.");
            }
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(s => s.ConfigureDbContext<SiteDbContext>(o => o.AddInterceptors(new FailingSaveInterceptor())));
    }
}

/// <summary>Production, migrated only up to AddAgents: AddLeads is pending, so lead capture is off.</summary>
public sealed class GatedSiteFactory : ProductionSiteFactory
{
    public const string BeforeLeads = "20261208203707_AddAgents";

    public TestClock Clock { get; } = new();

    public GatedSiteFactory() : base(f =>
    {
        f.Settings["Admin:Email"] = SiteFactory.AdminEmail;
        f.Settings["Admin:Password"] = SiteFactory.AdminPassword;
        f.Settings["LeadCapture:Worker:Enabled"] = "false";
    }, true, BeforeLeads)
    {
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(s => s.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock)));
    }
}
