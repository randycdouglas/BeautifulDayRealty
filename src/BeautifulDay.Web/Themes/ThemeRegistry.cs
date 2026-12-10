using System.Text.RegularExpressions;
using BeautifulDay.Web.Components.Shared;
using Microsoft.AspNetCore.Components;

namespace BeautifulDay.Web.Themes;

/// <summary>A font file to preload. HomeOnly: preload on "/" only.</summary>
public sealed record ThemeFont(string Asset, bool HomeOnly = false);

/// <summary>A theme is code: a stylesheet, a layout and a fixed list of markup overrides. The database stores only <see cref="Key"/>.</summary>
public sealed record ThemeDefinition
{
    /// <summary>^[a-z0-9-]{1,50}$ ; stored in the database.</summary>
    public required string Key { get; init; }
    public required string DisplayName { get; init; }
    /// <summary>One plain sentence for the admin card.</summary>
    public required string Description { get; init; }
    public required string Stylesheet { get; init; }
    /// <summary>A <see cref="LayoutComponentBase"/>.</summary>
    public required Type Layout { get; init; }
    public required string ThemeColor { get; init; }
    /// <summary>Site-root paths of the tab icon and the touch icon; Classic keeps the root files.</summary>
    public string IconPath { get; init; } = "/favicon.ico";
    public string TouchIconPath { get; init; } = "/apple-touch-icon.png";
    /// <summary>Null: the body has no class attribute.</summary>
    public string? BodyClass { get; init; }
    public IReadOnlyList<ThemeFont> FontPreloads { get; init; } = [];
    public IReadOnlyDictionary<Type, Type> Overrides { get; init; } = new Dictionary<Type, Type>();
    public required string PreviewImage { get; init; }
    public int PreviewWidth { get; init; } = 1200;
    public int PreviewHeight { get; init; } = 750;
}

/// <summary>The shared components a theme may replace the markup of. Logic, SEO and security components are never listed.</summary>
public static class ThemedComponents
{
    public static readonly IReadOnlySet<Type> Overridable = new HashSet<Type> { typeof(Hero), typeof(ImageTile), typeof(ClosingBand) };
}

public sealed partial class ThemeRegistry
{
    public const string DefaultKey = "classic";

    [GeneratedRegex("^[a-z0-9-]{1,50}$")]
    private static partial Regex KeyShape();

    private readonly List<ThemeDefinition> themes;

    public ThemeRegistry(IEnumerable<ThemeDefinition> themes)
    {
        var list = themes.ToList();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var t in list)
        {
            if (!KeyShape().IsMatch(t.Key)) throw new InvalidOperationException($"Theme key '{t.Key}' is not valid.");
            if (!seen.Add(t.Key)) throw new InvalidOperationException($"Two themes share the key '{t.Key}'.");
            if (!typeof(LayoutComponentBase).IsAssignableFrom(t.Layout)) throw new InvalidOperationException($"Theme '{t.Key}': Layout is not a layout component.");
            foreach (var (key, value) in t.Overrides)
            {
                if (!ThemedComponents.Overridable.Contains(key)) throw new InvalidOperationException($"Theme '{t.Key}': {key.Name} is not overridable.");
                if (!value.IsSubclassOf(key)) throw new InvalidOperationException($"Theme '{t.Key}': {value.Name} must inherit {key.Name}.");
            }
        }
        var classic = list.FirstOrDefault(t => t.Key == DefaultKey) ?? throw new InvalidOperationException("The 'classic' theme is required.");
        Default = classic;
        this.themes = [classic, .. list.Where(t => t != classic)];
    }

    /// <summary>Classic first, then registration order.</summary>
    public IReadOnlyList<ThemeDefinition> All => themes;
    public ThemeDefinition Default { get; }

    /// <summary>Trims and lower-cases (invariant); null when unknown.</summary>
    public ThemeDefinition? Find(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        var k = key.Trim().ToLowerInvariant();
        return themes.FirstOrDefault(t => t.Key == k);
    }

    public ThemeDefinition Resolve(string? key) => Find(key) ?? Default;
}
