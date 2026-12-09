using System.Diagnostics;
using System.Net;
using BeautifulDay.Web.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

/// <summary>A throwaway, migrated LocalDB database, dropped on dispose.</summary>
public sealed class TestDatabase : IDisposable
{
    public string Name { get; } = "BeautifulDayTest_" + Guid.NewGuid().ToString("N");

    /// <summary>Trusted connection by LocalDB name; for the test's own use.</summary>
    public string TestConnection => $"Server=(localdb)\\MSSQLLocalDB;Database={Name};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;Connect Timeout=5";

    public TestDatabase(bool create = true, string? migrateTo = null)
    {
        if (!create) return;
        using var db = Open();
        if (migrateTo is null) db.Database.Migrate();
        else db.GetService<IMigrator>().Migrate(migrateTo);
    }

    public SiteDbContext Open() => new(new DbContextOptionsBuilder<SiteDbContext>().UseSqlServer(TestConnection).Options);

    /// <summary>
    /// The app's startup checks reject a connection string that names (localdb), so a Production host reaches the same instance
    /// through its named pipe instead (the instance is running once the database exists).
    /// </summary>
    public string AppConnection
    {
        get
        {
            using (var db = new SiteDbContext(new DbContextOptionsBuilder<SiteDbContext>()
                .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=master;Trusted_Connection=True;TrustServerCertificate=True").Options))
            {
                db.Database.CanConnect(); // makes sure the instance is running
            }
            var info = Run("sqllocaldb", "info MSSQLLocalDB");
            var line = info.Split('\n').Select(l => l.Trim()).First(l => l.StartsWith("Instance pipe name:", StringComparison.OrdinalIgnoreCase));
            var pipe = line["Instance pipe name:".Length..].Trim();
            return $"Server={pipe};Database={Name};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;Connect Timeout=5";
        }
    }

    private static string Run(string file, string args)
    {
        using var p = Process.Start(new ProcessStartInfo(file, args) { RedirectStandardOutput = true, UseShellExecute = false })!;
        var text = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return text;
    }

    public void Dispose()
    {
        try
        {
            using var db = Open();
            db.Database.EnsureDeleted();
        }
        catch
        {
            // best effort cleanup of a throwaway database
        }
    }
}

/// <summary>
/// Boots the real site in the Production environment against a migrated LocalDB database, with key and media folders in a
/// temporary directory, a known internal token and base address <c>https://www.beautifuldayrealty.com</c>.
/// TestServer has no remote address, so a startup filter supplies one from the test-only header <c>X-Test-Remote-IP</c>.
/// </summary>
public class ProductionSiteFactory : WebApplicationFactory<Program>
{
    public const string Token = "test-internal-token-0123456789abcdef-xyz";
    public const string RemoteIpHeader = "X-Test-Remote-IP";
    public const string DefaultRemote = "203.0.113.9";

    private readonly bool createDatabase;
    private readonly string? migrateTo;
    private TestDatabase? database;

    public string Temp { get; } = Path.Combine(Path.GetTempPath(), "bdr-test-" + Guid.NewGuid().ToString("N"));
    public string KeyFolder => Path.Combine(Temp, "keys");
    public string MediaFolder => Path.Combine(Temp, "media");
    public Dictionary<string, string?> Settings { get; } = new();
    public string Environment { get; set; } = "Production";

    public ProductionSiteFactory() : this(null) { }

    internal ProductionSiteFactory(Action<ProductionSiteFactory>? configure, bool createDatabase = true, string? migrateTo = null)
    {
        this.createDatabase = createDatabase;
        this.migrateTo = migrateTo;
        configure?.Invoke(this);
    }

    public TestDatabase Database => database ??= new TestDatabase(createDatabase, migrateTo);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environment);
        var defaults = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = Database.AppConnection,
            ["DataProtection:KeyPath"] = KeyFolder,
            ["Media:Path"] = MediaFolder,
            ["Internal:JobToken"] = Token,
        };
        foreach (var (key, value) in defaults.Where(d => !Settings.ContainsKey(d.Key)).Concat(Settings))
        {
            builder.UseSetting(key, value ?? "");
        }
        builder.ConfigureServices(s => s.AddTransient<Microsoft.AspNetCore.Hosting.IStartupFilter, RemoteIpFilter>());
    }

    public HttpClient Client() => CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri("https://www.beautifuldayrealty.com"),
    });

    /// <summary>Sends one request to an absolute URL, optionally from a given remote address and with extra headers.</summary>
    public async Task<HttpResponseMessage> SendAsync(string url, HttpMethod? method = null, string? remote = null, params (string Name, string Value)[] headers)
    {
        var request = new HttpRequestMessage(method ?? HttpMethod.Get, url);
        if (remote is not null) request.Headers.Add(RemoteIpHeader, remote);
        foreach (var (name, value) in headers) request.Headers.TryAddWithoutValidation(name, value);
        return await Client().SendAsync(request);
    }

    public Task<HttpResponseMessage> GetAsync(string url, string? remote = null, params (string Name, string Value)[] headers) =>
        SendAsync(url, HttpMethod.Get, remote, headers);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            database?.Dispose();
            try { if (Directory.Exists(Temp)) Directory.Delete(Temp, true); } catch { /* temp folder */ }
        }
    }

    private sealed class RemoteIpFilter : Microsoft.AspNetCore.Hosting.IStartupFilter
    {
        public Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> Configure(Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                var value = context.Request.Headers[RemoteIpHeader].ToString();
                context.Connection.RemoteIpAddress = IPAddress.Parse(value.Length > 0 ? value : DefaultRemote);
                context.Request.Headers.Remove(RemoteIpHeader);
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}

/// <summary>Production with <c>Site:LaunchApproved=true</c>.</summary>
public sealed class LaunchedSiteFactory : ProductionSiteFactory
{
    public LaunchedSiteFactory() { Settings["Site:LaunchApproved"] = "true"; }
}

/// <summary>Production with <c>Site:LaunchApproved=false</c>, as before launch (the production file is launched since 2026-12-09).</summary>
public sealed class UnlaunchedSiteFactory : ProductionSiteFactory
{
    public UnlaunchedSiteFactory() { Settings["Site:LaunchApproved"] = "false"; }
}
