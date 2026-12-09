using Microsoft.AspNetCore.Authentication;
using BeautifulDay.Web.Common;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;

namespace BeautifulDay.Web.Themes;

/// <summary>
/// Preview (S12 section 8): a cookie that names a theme is honored only on an admin host, only for a signed-in admin, never on public paths
/// that must stay untouched. Nothing here can reach visitors, search engines or a cache.
/// </summary>
public static class ThemePreviewExtensions
{
    private static readonly string[] SkipExact = ["/sitemap.xml", "/robots.txt", "/healthz", "/favicon.ico", "/apple-touch-icon.png"];
    private static readonly string[] SkipPrefixes = ["/admin", "/account", "/internal", "/css/", "/fonts/", "/images/", "/media/"];

    public static CookieOptions CookieOptions(IHostEnvironment env) => new()
    {
        HttpOnly = true,
        Secure = !env.IsDevelopment(),
        SameSite = SameSiteMode.Lax,
        Path = "/",
        MaxAge = TimeSpan.FromHours(2),
    };

    public static IApplicationBuilder UseThemePreview(this IApplicationBuilder app, IConfiguration config) =>
        app.Use(async (context, next) =>
        {
            if (context.Request.Cookies.TryGetValue(ThemePreview.CookieName, out var cookie) && !string.IsNullOrEmpty(cookie)
                && config.GetSection("Admin:Hosts").GetChildren().Select(c => (c.Value ?? "").Trim()).Where(v => v.Length > 0).Contains(context.Request.Host.Host, StringComparer.OrdinalIgnoreCase))
            {
                var path = context.Request.Path.Value ?? "/";
                var skip = SkipExact.Contains(path, StringComparer.OrdinalIgnoreCase) || SkipPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase));
                if (!skip)
                {
                    var registry = context.RequestServices.GetRequiredService<ThemeRegistry>();
                    var theme = registry.Find(cookie);
                    if (theme is null)
                    {
                        context.Response.Cookies.Delete(ThemePreview.CookieName, new CookieOptions { Path = "/" });
                    }
                    else
                    {
                        var auth = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
                        if (auth.Succeeded && auth.Principal.IsInRole(AdminDefaults.Role))
                        {
                            context.Items[ThemePreview.ItemKey] = theme;
                            context.Response.OnStarting(() =>
                            {
                                context.Response.Headers.CacheControl = "no-store";
                                context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
                                return Task.CompletedTask;
                            });
                        }
                    }
                }
            }
            await next(context);
        });

    /// <summary>The two plain form posts behind the Appearance page. Under /admin, so admin-host-only and never cached.</summary>
    public static void MapThemePreview(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/admin/appearance/preview", async (HttpContext context, IAntiforgery antiforgery, ThemeRegistry registry, IHostEnvironment env) =>
        {
            if (!await Valid(context, antiforgery)) return Results.BadRequest();
            var theme = registry.Find(context.Request.Form["theme"].ToString());
            if (theme is null) return See("/admin/appearance");
            context.Response.Cookies.Append(ThemePreview.CookieName, theme.Key, CookieOptions(env));
            return See("/");
        }).DisableAntiforgery().RequireAuthorization(p => p.RequireRole(AdminDefaults.Role));

        endpoints.MapPost("/admin/appearance/preview/stop", async (HttpContext context, IAntiforgery antiforgery) =>
        {
            if (!await Valid(context, antiforgery)) return Results.BadRequest();
            context.Response.Cookies.Delete(ThemePreview.CookieName, new CookieOptions { Path = "/" });
            return See("/admin/appearance");
        }).DisableAntiforgery().RequireAuthorization(p => p.RequireRole(AdminDefaults.Role));
    }

    private static async Task<bool> Valid(HttpContext context, IAntiforgery antiforgery)
    {
        try { await antiforgery.ValidateRequestAsync(context); return true; }
        catch (AntiforgeryValidationException) { return false; }
    }

    private static IResult See(string location) => new StatusWithLocation(StatusCodes.Status303SeeOther, location);

    private sealed class StatusWithLocation(int status, string location) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.StatusCode = status;
            httpContext.Response.Headers.Location = location;
            return Task.CompletedTask;
        }
    }

}
