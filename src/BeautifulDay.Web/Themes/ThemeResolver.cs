using System.Collections.Concurrent;
using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Themes;

/// <param name="Theme">What this request renders.</param>
/// <param name="Active">What visitors see (the published theme).</param>
/// <param name="IsPreview">True only on an admin-host preview.</param>
public sealed record ThemeChoice(ThemeDefinition Theme, ThemeDefinition Active, bool IsPreview);

public static class ThemePreview
{
    public const string ItemKey = "BeautifulDay.ThemePreview";
    public const string CookieName = ".BeautifulDay.ThemePreview";
}

/// <summary>Singleton. Decides the theme of a request. Never throws.</summary>
public sealed class ThemeResolver(ThemeRegistry registry, SiteContent content, ILogger<ThemeResolver> log)
{
    private readonly ConcurrentDictionary<string, bool> warned = new();

    public async Task<ThemeChoice> ResolveAsync(HttpContext? http)
    {
        var active = registry.Default;
        try
        {
            var stored = ThemeSettings.Stored(await content.GetAsync());
            active = registry.Resolve(stored);
            if (stored is not null && registry.Find(stored) is null && warned.TryAdd(stored.Length > 60 ? stored[..60] : stored, true))
            {
                log.LogWarning("The stored theme '{Theme}' is not known; Classic is used.", stored.Length > 60 ? stored[..60] : stored);
            }
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "The theme could not be read; Classic is used.");
            return new ThemeChoice(registry.Default, registry.Default, false);
        }

        var path = http?.Request.Path ?? default;
        if (path.StartsWithSegments("/admin") || path.StartsWithSegments("/account")) return new ThemeChoice(registry.Default, active, false);
        if (http?.Items[ThemePreview.ItemKey] is ThemeDefinition preview) return new ThemeChoice(preview, active, true);
        return new ThemeChoice(active, active, false);
    }
}

/// <summary>Scoped: one per request. Set by App.razor before anything else renders.</summary>
public sealed class ThemeContext(ThemeRegistry registry)
{
    public ThemeChoice Choice { get; set; } = new(registry.Default, registry.Default, false);
    public ThemeDefinition Current => Choice.Theme;
}
