using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Web.Common;

/// <summary>
/// Run outside Development before the app accepts requests (D1.4). Collects every failure, logs one Critical entry and throws
/// <see cref="InvalidOperationException"/> whose message begins <c>Startup checks failed:</c>. Messages name the key or folder
/// and never contain a connection string, password or token.
/// </summary>
public static class StartupChecks
{
    public const string Prefix = "Startup checks failed:";

    public static async Task RunAsync(IServiceProvider services, IConfiguration config, IHostEnvironment env, ILogger logger)
    {
        var failures = Configuration(config, env, services.GetRequiredService<TrustedProxies>());
        failures.AddRange(await DatabaseAsync(services));

        if (string.IsNullOrWhiteSpace(config["Internal:JobToken"]))
        {
            logger.LogWarning("Internal:JobToken is blank; /internal/diag and the internal jobs are disabled.");
        }
        if (failures.Count == 0) return;

        var message = Prefix + string.Concat(failures.Select(f => Environment.NewLine + "- " + f));
        logger.LogCritical("{Message}", message);
        throw new InvalidOperationException(message);
    }

    public const int DefaultHstsDays = 30;
    public const int MinHstsDays = 1;
    public const int MaxHstsDays = 730;

    /// <summary>Checks 1 to 6 (no database).</summary>
    public static List<string> Configuration(IConfiguration config, IHostEnvironment env, TrustedProxies trusted)
    {
        var failures = new List<string>();

        // 1. Connection string.
        var connection = config.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connection)) failures.Add("ConnectionStrings:Default is not set.");
        else if (connection.Contains("REPLACE", StringComparison.OrdinalIgnoreCase)) failures.Add("ConnectionStrings:Default still holds a REPLACE placeholder.");
        else if (connection.Contains("(localdb)", StringComparison.OrdinalIgnoreCase)) failures.Add("ConnectionStrings:Default names (localdb); set the hosting database in the server's appsettings.Local.json.");

        // 2. Canonical origin.
        var origin = (config["Site:CanonicalOrigin"] ?? "").Trim();
        var originOk = Uri.TryCreate(origin, UriKind.Absolute, out var originUri)
            && originUri.Scheme == Uri.UriSchemeHttps
            && originUri.AbsolutePath == "/" && originUri.Query.Length == 0 && originUri.Fragment.Length == 0 && originUri.UserInfo.Length == 0
            && (origin.Equals(originUri.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase)
                || origin.Equals(originUri.GetLeftPart(UriPartial.Authority) + "/", StringComparison.OrdinalIgnoreCase));
        if (!originOk) failures.Add("Site:CanonicalOrigin must be an absolute https origin with no path, query or trailing content.");

        // 3. Hosts.
        var adminHosts = Entries(config, "Admin:Hosts");
        if (adminHosts.Count == 0) failures.Add("Admin:Hosts has no entry.");
        var canonicalHost = originOk ? originUri!.Host : null;
        foreach (var host in Entries(config, "Site:RedirectHosts"))
        {
            if (canonicalHost is not null && host.Equals(canonicalHost, StringComparison.OrdinalIgnoreCase))
                failures.Add($"Site:RedirectHosts must not contain the canonical host '{host}'.");
            else if (adminHosts.Contains(host, StringComparer.OrdinalIgnoreCase))
                failures.Add($"Site:RedirectHosts must not contain the admin host '{host}'.");
        }

        // 4. Folders.
        var webRoot = Path.GetFullPath(env.ContentRootPath is { Length: > 0 } root
            ? (string.IsNullOrEmpty((env as IWebHostEnvironment)?.WebRootPath) ? Path.Combine(root, "wwwroot") : ((IWebHostEnvironment)env).WebRootPath)
            : "wwwroot");
        var resolved = new Dictionary<string, string>();
        foreach (var key in new[] { SitePaths.KeyPathKey, SitePaths.MediaPathKey })
        {
            var raw = (config[key] ?? "").Trim();
            if (raw.Length == 0) { failures.Add($"{key} is not set."); continue; }
            if (raw.Contains("REPLACE", StringComparison.OrdinalIgnoreCase)) { failures.Add($"{key} still holds a REPLACE placeholder."); continue; }
            var folder = SitePaths.Resolve(config, key, env.ContentRootPath)!;
            if (IsInside(folder, webRoot)) { failures.Add($"{key} must not be inside the web root ('{folder}')."); continue; }
            resolved[key] = folder;
        }
        if (resolved.Count == 2 && SamePath(resolved[SitePaths.KeyPathKey], resolved[SitePaths.MediaPathKey]))
        {
            failures.Add($"{SitePaths.KeyPathKey} and {SitePaths.MediaPathKey} must be two different folders.");
        }
        else
        {
            foreach (var (key, folder) in resolved)
            {
                if (!SitePaths.IsWritable(folder)) failures.Add($"{key}: the folder '{folder}' cannot be created or written.");
            }
        }

        // 5. Forwarded header entries.
        failures.AddRange(trusted.Errors);

        // 6. HSTS lifetime (S10 H-8).
        var hsts = (config["Security:HstsDays"] ?? "").Trim();
        if (hsts.Length > 0 && (!int.TryParse(hsts, out var days) || days < MinHstsDays || days > MaxHstsDays))
            failures.Add($"Security:HstsDays must be a whole number of days from {MinHstsDays} to {MaxHstsDays}.");
        return failures;
    }

    /// <summary>Check 6: the database answers and has no pending migration.</summary>
    public static async Task<List<string>> DatabaseAsync(IServiceProvider services)
    {
        var failures = new List<string>();
        try
        {
            var factory = services.GetRequiredService<IDbContextFactory<SiteDbContext>>();
            await using var db = await factory.CreateDbContextAsync();
            if (!await db.Database.CanConnectAsync())
            {
                failures.Add("The database does not answer (ConnectionStrings:Default).");
            }
            else
            {
                var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
                var failure = PendingFailure(pending);
                if (failure is not null) failures.Add(failure);
                else if (pending.Count > 0)
                {
                    services.GetService<ILoggerFactory>()?.CreateLogger(typeof(StartupChecks)).LogWarning(OptionalMessage);
                }
            }
        }
        catch (Exception)
        {
            failures.Add("The database does not answer (ConnectionStrings:Default).");
        }
        return failures;
    }

    /// <summary>Migrations the app may start without (S6 L-1): lead capture simply stays off until they are imported.</summary>
    public static readonly string[] OptionalMigrationSuffixes = [LeadSchema.MigrationSuffix];

    public const string OptionalMessage = "Lead capture is off: migration AddLeads has not been imported. Import schema.sql (scripts/make-schema.ps1) in the hosting panel; forms switch on by themselves afterwards.";

    public static bool IsOptional(string migration) => OptionalMigrationSuffixes.Any(s => migration.EndsWith(s, StringComparison.Ordinal));

    /// <summary>The failure for a list of pending migration names, or null when none is pending or every pending one is optional. The message lists every pending migration.</summary>
    public static string? PendingFailure(IReadOnlyList<string> pending)
    {
        if (pending.All(IsOptional)) return null;
        return "The database is behind; pending migrations: " + string.Join(", ", pending) + ". Import schema.sql (scripts/make-schema.ps1) in the hosting panel.";
    }

    private static List<string> Entries(IConfiguration config, string key) =>
        config.GetSection(key).GetChildren().Select(c => (c.Value ?? "").Trim()).Where(v => v.Length > 0).ToList();

    private static string Slashed(string path) => path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

    private static bool SamePath(string a, string b) => string.Equals(Slashed(a), Slashed(b), StringComparison.OrdinalIgnoreCase);

    private static bool IsInside(string folder, string parent) => Slashed(folder).StartsWith(Slashed(parent), StringComparison.OrdinalIgnoreCase);
}
