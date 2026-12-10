using BeautifulDay.Web.Components.Shared;
using BeautifulDay.Web.Components.Themes.Signature;

namespace BeautifulDay.Web.Themes;

/// <summary>Signature, Evergreen and Gold: its own layout, three markup overrides and a stylesheet scoped under <c>.bdr-signature</c>.</summary>
public static class SignatureTheme
{
    /// <summary>
    /// Contract classes that Classic's stylesheet styles but Signature does not need, with the reason.
    /// </summary>
    public static readonly IReadOnlySet<string> UnusedContractClasses = new HashSet<string>
    {
        "hero--photo", "hero__text",                    // SignatureHero (override of Hero) emits hero--home / hero--page and wrap / copy instead
        "tile__media", "tile__media--portrait",         // SignatureImageTile (override of ImageTile) emits photo / person instead
        "closing-band__inner",                          // SignatureClosingBand (override of ClosingBand) emits wrap / split instead
    };
    public static readonly ThemeDefinition Definition = new()
    {
        Key = "signature",
        DisplayName = "Signature — Evergreen & Gold",
        Description = "Evergreen and gold on warm ivory, with large photographs and serif headlines.",
        Stylesheet = "css/themes/signature.css",
        Layout = typeof(SignatureLayout),
        ThemeColor = "#203e36",
        IconPath = "/images/themes/signature/favicon.ico",
        TouchIconPath = "/images/themes/signature/apple-touch-icon.png",
        BodyClass = "bdr-signature",
        FontPreloads = [new("fonts/playfair-display.woff2"), new("fonts/dm-sans.woff2")],
        Overrides = new Dictionary<Type, Type>
        {
            [typeof(Hero)] = typeof(SignatureHero),
            [typeof(ImageTile)] = typeof(SignatureImageTile),
            [typeof(ClosingBand)] = typeof(SignatureClosingBand),
        },
        PreviewImage = "images/themes/signature.webp",
    };
}
