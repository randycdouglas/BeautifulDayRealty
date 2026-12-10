using BeautifulDay.Web.Common;
using BeautifulDay.Web.Components;
using BeautifulDay.Web.Data;
using BeautifulDay.Web.Themes;
using System.Threading.RateLimiting;
using BeautifulDay.Web.Common.Email;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Untracked per-machine/per-server secrets (connection string, mail, admin bootstrap). Loaded last so it wins.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

builder.Services.AddRazorComponents();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
builder.Services.AddMemoryCache();
builder.Services.AddDbContextFactory<SiteDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddSingleton<SiteContent>();
builder.Services.AddSingleton<ILiveRoutes, LiveRoutes>();
builder.Services.AddSingleton<DraftPreview>();
builder.Services.AddSingleton<TrustedProxies>();
builder.Services.AddSingleton<IndexingPolicy>();
builder.Services.AddSingleton<MediaStore>();
builder.Services.AddSingleton<MediaLibrary>();

// Themes (S12): Classic is the default; the chosen theme is one content block (site.theme).
builder.Services.AddSingleton(BeautifulDay.Web.Themes.ClassicTheme.Definition);
builder.Services.AddSingleton(BeautifulDay.Web.Themes.SignatureTheme.Definition);
builder.Services.AddSingleton<BeautifulDay.Web.Themes.ThemeRegistry>();
builder.Services.AddSingleton<BeautifulDay.Web.Themes.ThemeResolver>();
builder.Services.AddScoped<BeautifulDay.Web.Themes.ThemeContext>();

// Lead capture (S6): the schema gate, form tokens, mail and the outbox worker.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LeadSchema>();
builder.Services.AddSingleton<LeadFormToken>();
builder.Services.AddSingleton<MailSettings>();
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddSingleton<OutboxDrainer>();
builder.Services.AddHostedService<OutboxWorker>();
builder.Services.AddSingleton<SiteTime>();

// Listing area (L10-A): the admin page reads and sets the search service's parish filter. No redirects are followed.
builder.Services.AddHttpClient(SearchAreaClient.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton<SearchAreaClient>();

// Rentals search (S15): the admin page reads and sets the tenant office IDs on the search service. No redirects are followed.
builder.Services.AddHttpClient(SearchOfficeClient.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton<SearchOfficeClient>();

// Appearance sync (S17): the search site follows the Appearance choice. Pushed on save and retried by a worker. No redirects are followed.
builder.Services.AddHttpClient(SearchAppearanceClient.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton<SearchAppearanceClient>();
builder.Services.AddSingleton<BeautifulDay.Web.Themes.SearchAppearanceSync>();
builder.Services.AddHostedService<BeautifulDay.Web.Themes.SearchAppearanceWorker>();

// Identity (S3): admin users only, role Admin, cookie sign-in, lockout on, no public registration.
builder.Services.AddScoped(sp => sp.GetRequiredService<IDbContextFactory<SiteDbContext>>().CreateDbContext());
builder.Services.AddIdentity<IdentityUser, IdentityRole>(o =>
{
    o.User.RequireUniqueEmail = true;
    o.Password.RequiredLength = AdminDefaults.MinimumPasswordLength;
    o.Password.RequireDigit = false;
    o.Password.RequireLowercase = false;
    o.Password.RequireUppercase = false;
    o.Password.RequireNonAlphanumeric = false;
    o.Lockout.AllowedForNewUsers = true;
    o.Lockout.MaxFailedAccessAttempts = 5;
    o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
}).AddEntityFrameworkStores<SiteDbContext>();
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = ".BeautifulDay.Admin";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.LoginPath = AdminDefaults.LoginPath;
    o.ReturnUrlParameter = "returnUrl";
    o.AccessDeniedPath = AdminDefaults.LoginPath;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;
});
builder.Services.AddAuthorization();

// Proxy trust (D1.3): nothing is trusted by default; only the configured networks and addresses.
builder.Services.AddOptions<ForwardedHeadersOptions>().Configure<TrustedProxies>((o, trusted) =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 1;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
    foreach (var network in trusted.Networks) o.KnownIPNetworks.Add(network);
    foreach (var proxy in trusted.Proxies) o.KnownProxies.Add(proxy);
});
builder.Services.AddHttpsRedirection(o =>
{
    o.HttpsPort = 443;
    o.RedirectStatusCode = StatusCodes.Status308PermanentRedirect;
});
builder.Services.AddHsts(o =>
{
    // S10 H-8: the lifetime is a setting (default 30 days); launch raises it to 365. Startup checks reject a value outside 1 to 730.
    o.MaxAge = TimeSpan.FromDays(Math.Clamp(builder.Configuration.GetValue("Security:HstsDays", StartupChecks.DefaultHstsDays), StartupChecks.MinHstsDays, StartupChecks.MaxHstsDays));
    o.IncludeSubDomains = false;
    o.Preload = false;
});

// Data protection keys persist to a folder when one is configured (D1.4); no key encryption at rest.
builder.Services.AddDataProtection().SetApplicationName("BeautifulDay.Web");
builder.Services.AddOptions<KeyManagementOptions>().Configure<IConfiguration, IHostEnvironment, ILoggerFactory>((o, config, env, loggers) =>
{
    var folder = SitePaths.Resolve(config, SitePaths.KeyPathKey, env.ContentRootPath);
    if (folder is not null)
    {
        Directory.CreateDirectory(folder);
        o.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(folder), loggers);
    }
});

// Rate limit (S6 5.4): only POSTs to the four form paths are limited, per client address, shared across the four paths.
builder.Services.AddRateLimiter(o =>
{
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        // Sign-in posts (S10 H-10): 10 per client address per 5 minutes, on top of Identity lockout.
        if (HttpMethods.IsPost(context.Request.Method) && string.Equals(context.Request.Path.Value?.TrimEnd('/'), AdminDefaults.LoginPath, StringComparison.OrdinalIgnoreCase))
        {
            var loginSettings = context.RequestServices.GetRequiredService<IConfiguration>();
            var loginKey = "login:" + (ClientAddress.Resolve(context, context.RequestServices.GetRequiredService<TrustedProxies>())?.ToString() ?? "unknown");
            return RateLimitPartition.GetFixedWindowLimiter(loginKey, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, loginSettings.GetValue("Security:LoginRateLimit:Permits", 10)),
                Window = TimeSpan.FromMinutes(Math.Max(1, loginSettings.GetValue("Security:LoginRateLimit:WindowMinutes", 5))),
                QueueLimit = 0,
                AutoReplenishment = true,
            });
        }
        if (!HttpMethods.IsPost(context.Request.Method) || LeadForms.ForPath(context.Request.Path.Value) is null)
        {
            return RateLimitPartition.GetNoLimiter("not-a-lead-post");
        }
        var settings = context.RequestServices.GetRequiredService<IConfiguration>();
        var key = ClientAddress.Resolve(context, context.RequestServices.GetRequiredService<TrustedProxies>())?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, settings.GetValue("LeadCapture:RateLimit:Permits", 10)),
            Window = TimeSpan.FromMinutes(Math.Max(1, settings.GetValue("LeadCapture:RateLimit:WindowMinutes", 10))),
            QueueLimit = 0,
            AutoReplenishment = true,
        });
    });
    o.OnRejected = async (context, ct) =>
    {
        var response = context.HttpContext.Response;
        response.StatusCode = StatusCodes.Status429TooManyRequests;
        response.Headers.RetryAfter = "600";
        response.Headers.CacheControl = "no-store";
        response.ContentType = "text/plain; charset=utf-8";
        // A body is written so the status-code page does not replace this response.
        await response.WriteAsync("Too many requests. Please wait a few minutes and try again.", ct);
    };
});

var app = builder.Build();
var config = app.Configuration;
var development = app.Environment.IsDevelopment();

if (development)
{
    // Only Development calls Migrate(); elsewhere the schema comes from the imported script (D1.1).
    await Seeder.MigrateAndSeedAsync(app.Services, config);
    await AdminBootstrap.RunAsync(app.Services, config);
}
else
{
    await StartupChecks.RunAsync(app.Services, config, app.Environment, app.Logger);
    await Seeder.SeedAsync(app.Services, config);
    await AdminBootstrap.RunAsync(app.Services, config);
}

// Order: forwarded headers, security headers, indexing header, canonical redirect, HTTPS redirection, HSTS, admin-only host gate,
// exception handler and status pages, admin path rules, community address redirects (S13), antiforgery, endpoints (D1.3). The indexing header sits before the redirects so
// that the apex 301 and the HTTPS redirect carry it too (D1 acceptance, Indexing).
if (!app.Services.GetRequiredService<TrustedProxies>().IsEmpty)
{
    app.UseForwardedHeaders();
}
app.UseSecurityHeaders();
app.UseIndexingHeader();
app.UseCanonicalRedirect(config);
if (!development)
{
    if (config.GetValue("Security:HttpsRedirect", true)) app.UseHttpsRedirection();
    if (config.GetValue("Security:Hsts", true)) app.UseHsts();
}
app.UseThemePreview(config);
app.UseAdminOnlyHostGate(config);
if (!development)
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAdminPathRules(config);
app.UseCommunityRedirects();

// Body-size cap for the four lead forms (S6 5.4). Admin uploads are unaffected.
app.Use(async (context, next) =>
{
    if (HttpMethods.IsPost(context.Request.Method) && LeadForms.ForPath(context.Request.Path.Value) is not null
        && context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
    {
        limit.MaxRequestBodySize = 64 * 1024;
    }
    await next(context);
});
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.UseAntiforgery();

// A failed antiforgery check on a lead form answers a bare 400, so the status page shows the friendly "form could not be processed" copy (S6 L-12).
app.Use(async (context, next) =>
{
    if (HttpMethods.IsPost(context.Request.Method) && LeadForms.ForPath(context.Request.Path.Value) is not null
        && context.Features.Get<IAntiforgeryValidationFeature>() is { IsValid: false })
    {
        // The status page re-executes /not-found; make that a plain GET so the antiforgery middleware and the form do not run again.
        context.Features.Set<IAntiforgeryValidationFeature>(null);
        context.Features.Set<IFormFeature>(null);
        context.Request.Method = HttpMethods.Get;
        context.Request.ContentType = null;
        context.Request.ContentLength = null;
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }
    await next(context);
});

app.MapStaticAssets();
app.MapHealthChecks("/healthz");
app.MapRobots();
app.MapSitemap();
app.MapDiagnostics();
app.MapMedia();
app.MapOutboxJob();
app.MapLeadIntake();
app.MapLeadExport();
app.MapAccountEndpoints();
app.MapThemePreview();
app.MapRazorComponents<App>();

app.Run();

public partial class Program;
