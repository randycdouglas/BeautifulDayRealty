using BeautifulDay.Web.Components.Layout;

namespace BeautifulDay.Web.Themes;

/// <summary>The original design. Frozen: <c>site.css</c> and the Classic markup are pinned by tests.</summary>
public static class ClassicTheme
{
    public static readonly ThemeDefinition Definition = new()
    {
        Key = "classic",
        DisplayName = "Classic",
        Description = "The original black, silver and ivory design.",
        Stylesheet = "css/site.css",
        Layout = typeof(MainLayout),
        ThemeColor = "#000000",
        FontPreloads = [new("fonts/cormorant-garamond.woff2"), new("fonts/dm-sans.woff2"), new("fonts/cormorant-garamond-italic.woff2", HomeOnly: true)],
        PreviewImage = "images/themes/classic.webp",
    };
}
