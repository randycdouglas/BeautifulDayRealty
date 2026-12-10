using System.Net;
using System.Security.Cryptography;
using System.Text;
using BeautifulDay.Web.Data;
using BeautifulDay.Web.Seo;
using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Web.Common;

/// <summary>Host rules (D1.2), indexing header and the plain endpoints: <c>/robots.txt</c> and <c>/internal/diag</c> (D1.4, D1.5).</summary>
public static class SiteEndpoints
{
    public const string InternalTokenHeader = "X-Internal-Token";

    private static readonly string[] AdminHostExact = ["/healthz", "/robots.txt", "/favicon.ico", "/apple-touch-icon.png"];
    private static readonly string[] AdminHostPrefixes = ["/admin", "/account", "/css/", "/fonts/", "/images/", "/media/"];

    /// <summary>301 (GET, HEAD) or 308 from a host in <c>Site:RedirectHosts</c> to the canonical origin, path and query kept (D1.2).</summary>
    public static IApplicationBuilder UseCanonicalRedirect(this IApplicationBuilder app, IConfiguration config) =>
        app.Use(async (context, next) =>
        {
            var host = context.Request.Host.Host;
            var origin = (config["Site:CanonicalOrigin"] ?? "").Trim().TrimEnd('/');
            if (origin.Length > 0 && Hosts(config, "Site:RedirectHosts").Contains(host, StringComparer.OrdinalIgnoreCase))
            {
                var request = context.Request;
                var safe = HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method);
                context.Response.StatusCode = safe ? StatusCodes.Status301MovedPermanently : StatusCodes.Status308PermanentRedirect;
                context.Response.Headers.Location = origin + request.PathBase.ToUriComponent() + request.Path.ToUriComponent() + request.QueryString.ToUriComponent();
                return;
            }
            await next(context);
        });

    /// <summary>
    /// 301 from an old community address to the current one (S13 A-4): GET and HEAD, <c>/communities/{segment}</c> only, query kept, one hop.
    /// A current address, an unknown segment and a hidden community's addresses fall through (the last two answer 404).
    /// </summary>
    public static IApplicationBuilder UseCommunityRedirects(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var request = context.Request;
            if ((HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
                && request.Path.StartsWithSegments("/communities", StringComparison.OrdinalIgnoreCase, out var remainder) && remainder.HasValue)
            {
                var segment = remainder.Value!.TrimStart('/');
                if (segment.EndsWith('/')) segment = segment[..^1];
                if (segment.Length > 0 && !segment.Contains('/'))
                {
                    var snap = await context.RequestServices.GetRequiredService<SiteContent>().GetAsync(context.RequestAborted);
                    if (snap.PublicCommunityAt(segment) is null && snap.MovedCommunity(segment) is { } target)
                    {
                        context.Response.StatusCode = StatusCodes.Status301MovedPermanently;
                        context.Response.Headers.Location = request.PathBase.ToUriComponent() + target.Path + request.QueryString.ToUriComponent();
                        return;
                    }
                }
            }
            await next(context);
        });

    /// <summary>
    /// The content security policy (S10 H-1): the site ships no script, so <c>script-src 'none'</c>. JSON-LD blocks are data, not executed script.
    /// The same policy applies to admin. Any change must be deliberate.
    /// </summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'none'; style-src 'self'; img-src 'self' data:; font-src 'self'; connect-src 'self'; form-action 'self'; base-uri 'self'; frame-ancestors 'none'; object-src 'none'";

    /// <summary>
    /// Security headers on every response (S10 6.1), and <c>no-transform</c> on HTML so Cloudflare does not rewrite e-mail addresses to need a script the policy blocks (H-2).
    /// Static assets keep their own caching.
    /// </summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers["Content-Security-Policy"] = ContentSecurityPolicy;
                headers["X-Content-Type-Options"] = "nosniff";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers["X-Frame-Options"] = "DENY";
                headers["Permissions-Policy"] = "camera=(), geolocation=(), microphone=(), payment=(), usb=()";
                headers["Cross-Origin-Opener-Policy"] = "same-origin";
                if (context.Response.ContentType is { } type && type.StartsWith("text/html", StringComparison.OrdinalIgnoreCase))
                {
                    var cache = headers.CacheControl.ToString();
                    if (cache.Length == 0) headers.CacheControl = "no-cache, no-transform";
                    else if (!cache.Contains("no-transform", StringComparison.OrdinalIgnoreCase)) headers.CacheControl = cache + ", no-transform";
                }
                return Task.CompletedTask;
            });
            await next(context);
        });

    /// <summary><c>X-Robots-Tag: noindex, nofollow</c> on every response that is not indexable (D1.5).</summary>
    public static IApplicationBuilder UseIndexingHeader(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var policy = context.RequestServices.GetRequiredService<IndexingPolicy>();
            if (!policy.IsIndexable(context))
            {
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
                    return Task.CompletedTask;
                });
            }
            await next(context);
        });

    /// <summary>On an admin-only host, <c>/</c> goes to <c>/admin</c> (S3) and a plain unbranded 404 for everything except health, robots, admin routes and static assets (D1.2).</summary>
    public static IApplicationBuilder UseAdminOnlyHostGate(this IApplicationBuilder app, IConfiguration config) =>
        app.Use(async (context, next) =>
        {
            if (IsAdminOnlyHost(config, context.Request.Host.Host))
            {
                var path = context.Request.Path.Value ?? "/";
                // A signed-in admin previewing a theme (S12 8.1) may read public pages; nothing else is let through, and a form sent from a preview saves nothing.
                var previewing = context.Items.ContainsKey(Themes.ThemePreview.ItemKey);
                var safeMethod = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method);
                if (path == "/" && !(previewing && safeMethod))
                {
                    context.Response.Redirect(AdminDefaults.Home);
                    return;
                }
                var allowed = path == "/" || AdminHostExact.Contains(path, StringComparer.OrdinalIgnoreCase)
                    || AdminHostPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase));
                if (!allowed && previewing)
                {
                    if (safeMethod) { await next(context); return; }
                    context.Response.StatusCode = StatusCodes.Status303SeeOther;
                    context.Response.Headers.Location = context.Request.Path.ToUriComponent();
                    return;
                }
                if (!allowed)
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    context.Response.ContentType = "text/plain; charset=utf-8";
                    await context.Response.WriteAsync("Not found");
                    return;
                }
            }
            await next(context);
        });

    public static bool IsAdminOnlyHost(IConfiguration config, string host) =>
        Hosts(config, "Admin:Hosts").Contains(host, StringComparer.OrdinalIgnoreCase)
        && !string.Equals(host, IndexingPolicy.CanonicalHost(config), StringComparison.OrdinalIgnoreCase);

    private static List<string> Hosts(IConfiguration config, string key) =>
        config.GetSection(key).GetChildren().Select(c => (c.Value ?? "").Trim()).Where(v => v.Length > 0).ToList();

    public static void MapRobots(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/robots.txt", (HttpContext context, IndexingPolicy policy, IConfiguration config) =>
        {
            var origin = PageMeta.Origin(config["Site:CanonicalOrigin"]);
            var body = policy.IsIndexable(context)
                ? "User-agent: *\nDisallow: /thanks/\nDisallow: /admin\nDisallow: /account\nDisallow: /internal\n" + (origin is null ? "" : $"Sitemap: {origin}/sitemap.xml\n")
                : "User-agent: *\nDisallow: /\n";
            return Results.Text(body, "text/plain", Encoding.UTF8);
        });

    /// <summary><c>GET /sitemap.xml</c>: the live public routes when the response is indexable (Production, launched, canonical host); otherwise 404 (H-7).</summary>
    public static void MapSitemap(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/sitemap.xml", async (HttpContext context, IndexingPolicy policy, IConfiguration config, SiteContent content, ILiveRoutes routes) =>
        {
            if (!policy.IsIndexable(context)) return Results.NotFound();
            var entries = await SiteMap.BuildAsync(config["Site:CanonicalOrigin"], content, routes);
            context.Response.Headers.CacheControl = "public, max-age=3600";
            return Results.Text(SiteMap.ToXml(entries), "application/xml; charset=utf-8");
        });

    public static void MapDiagnostics(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/internal/diag", async (HttpContext context, IConfiguration config, IHostEnvironment env, TrustedProxies trusted, IndexingPolicy policy, IDbContextFactory<SiteDbContext> factory, LeadSchema leadSchema) =>
        {
            var token = config["Internal:JobToken"] ?? "";
            var supplied = context.Request.Headers[InternalTokenHeader].ToString();
            if (token.Length < 32 || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied), Encoding.UTF8.GetBytes(token)))
            {
                return Results.NotFound();
            }

            var request = context.Request;
            var remote = context.Connection.RemoteIpAddress;
            string Header(string name) => request.Headers.TryGetValue(name, out var v) && v.Count > 0 ? v.ToString() : "(absent)";
            var forwardedProto = request.Headers.ContainsKey("X-Forwarded-Proto") ? Header("X-Forwarded-Proto") : Header("X-Original-Proto");

            string Folder(string key)
            {
                var folder = SitePaths.Resolve(config, key, env.ContentRootPath);
                return folder is null ? "(not set)" : $"{folder} ({(SitePaths.IsWritable(folder) ? "writable" : "not writable")})";
            }

            int applied = -1, pending = -1;
            try
            {
                await using var db = await factory.CreateDbContextAsync();
                applied = (await db.Database.GetAppliedMigrationsAsync()).Count();
                pending = (await db.Database.GetPendingMigrationsAsync()).Count();
            }
            catch (Exception)
            {
                // reported as -1 below
            }

            var launch = config.GetValue<bool>("Site:LaunchApproved");
            var text = string.Join('\n',
                $"environment: {env.EnvironmentName}",
                $"scheme: {request.Scheme}",
                $"host: {request.Host}",
                $"remote address: {remote?.ToString() ?? "(none)"}",
                $"remote trusted: {(trusted.IsTrusted(remote) ? "yes" : "no")}",
                $"X-Forwarded-Proto: {forwardedProto}",
                $"X-Forwarded-For: {Header("X-Forwarded-For")}",
                $"CF-Connecting-IP: {Header("CF-Connecting-IP")}",
                $"client address: {ClientAddress.Resolve(context, trusted)?.ToString() ?? "(none)"}",
                $"launch approved: {(launch ? "yes" : "no")}",
                $"indexable: {(policy.IsIndexable(context) ? "yes" : "no")}",
                $"key folder: {Folder(SitePaths.KeyPathKey)}",
                $"media folder: {Folder(SitePaths.MediaPathKey)}",
                $"applied migrations: {applied}",
                $"pending: {pending}",
                $"lead capture: {(await leadSchema.IsReadyAsync() ? "on" : "off (AddLeads pending)")}",
                $"lead intake: {(LeadIntake.IsConfigured(config) ? "configured" : "not configured")}") + "\n";

            context.Response.Headers.CacheControl = "no-store";
            return Results.Text(text, "text/plain", Encoding.UTF8);
        });
}
