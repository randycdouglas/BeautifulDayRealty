using BeautifulDay.Web.Common;
using BeautifulDay.Web.Components;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Untracked per-machine/per-server secrets (connection string, mail, admin bootstrap). Loaded last so it wins.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

builder.Services.AddRazorComponents();
builder.Services.AddHealthChecks();
builder.Services.AddMemoryCache();
builder.Services.AddDbContextFactory<SiteDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddSingleton<SiteContent>();
builder.Services.AddSingleton<ILiveRoutes, LiveRoutes>();
builder.Services.AddSingleton<DraftPreview>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // Production gets idempotent SQL scripts, never Migrate() at startup (ARCHITECTURE section 3).
    await Seeder.MigrateAndSeedAsync(app.Services, app.Configuration);
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapHealthChecks("/healthz");
app.MapRazorComponents<App>();

app.Run();

public partial class Program;
