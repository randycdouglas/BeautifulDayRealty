using System.Text.Json;
using System.Text.Json.Nodes;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Seo;

/// <summary>
/// Structured data (BD section 7, S10 section 4): the brokerage node, breadcrumbs, a <c>Person</c> on agent profiles and an <c>Article</c> on guides.
/// Built from JSON objects with the default encoder (which escapes angle brackets and ampersands), never by string concatenation.
/// A blank value omits its property; nothing is ever serialized as an empty string. A null origin emits nothing.
/// </summary>
public static class JsonLdBuilder
{
    private const string Context = "https://schema.org";

    private static string Serialize(JsonObject root) => root.ToJsonString(new JsonSerializerOptions { WriteIndented = false });

    private static JsonObject Root(string type)
    {
        var root = new JsonObject { ["@context"] = Context };
        root["@type"] = type;
        return root;
    }

    private static JsonObject OrganizationRef(string origin, SiteSettings settings)
    {
        var org = new JsonObject { ["@type"] = "Organization", ["@id"] = origin + "/#brokerage" };
        if (!string.IsNullOrWhiteSpace(settings.LegalName)) org["name"] = settings.LegalName.Trim();
        return org;
    }

    /// <summary>The brokerage as a <c>RealEstateAgent</c> (the shape of <c>brokerage.schema.template.json</c>, then the optional properties); null when no origin is set.</summary>
    public static string? Brokerage(string? origin, SiteSettings settings)
    {
        origin = PageMeta.Origin(origin);
        if (origin is null) return null;

        var root = Root("RealEstateAgent");
        root["@id"] = origin + "/#brokerage";
        if (!string.IsNullOrWhiteSpace(settings.LegalName)) root["name"] = settings.LegalName.Trim();
        root["url"] = origin + "/";
        root["logo"] = origin + PageMeta.LogoPath;
        if (new[] { settings.Street, settings.City, settings.State, settings.Postal }.All(v => !string.IsNullOrWhiteSpace(v)))
        {
            root["address"] = new JsonObject
            {
                ["@type"] = "PostalAddress",
                ["streetAddress"] = settings.Street.Trim(),
                ["addressLocality"] = settings.City.Trim(),
                ["addressRegion"] = settings.State.Trim(),
                ["postalCode"] = settings.Postal.Trim(),
                ["addressCountry"] = "US",
            };
        }
        var areas = (settings.AreasServedText ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(a => a.Length > 0).ToList();
        if (areas.Count > 0)
        {
            var array = new JsonArray();
            foreach (var area in areas) array.Add(new JsonObject { ["@type"] = "AdministrativeArea", ["name"] = area });
            root["areaServed"] = array;
        }
        if (settings.PhoneVerified && !string.IsNullOrWhiteSpace(settings.Phone)) root["telephone"] = settings.Phone.Trim();
        if (!string.IsNullOrWhiteSpace(settings.Email)) root["email"] = settings.Email.Trim();
        var sameAs = new[] { settings.FacebookUrl, settings.InstagramUrl, settings.GoogleBusinessProfileUrl }
            .Where(u => !string.IsNullOrWhiteSpace(u)).Select(u => u.Trim()).ToList();
        if (sameAs.Count > 0)
        {
            var array = new JsonArray();
            foreach (var url in sameAs) array.Add(url);
            root["sameAs"] = array;
        }
        return Serialize(root);
    }

    /// <summary>
    /// A <c>BreadcrumbList</c>: "Home", then each crumb; a crumb with an address points at <paramref name="origin"/> plus it, and the last crumb
    /// points at <paramref name="pageUrl"/> (the page's canonical URL). Null when no origin is set or there are no crumbs.
    /// </summary>
    public static string? Breadcrumbs(string? origin, IReadOnlyList<(string Name, string? Href)> crumbs, string? pageUrl)
    {
        origin = PageMeta.Origin(origin);
        if (origin is null || crumbs.Count == 0) return null;

        var items = new JsonArray();
        JsonObject Item(int position, string name, string? item)
        {
            var node = new JsonObject { ["@type"] = "ListItem", ["position"] = position, ["name"] = name };
            if (!string.IsNullOrWhiteSpace(item)) node["item"] = item;
            return node;
        }
        items.Add(Item(1, "Home", origin + "/"));
        for (var i = 0; i < crumbs.Count; i++)
        {
            var (name, href) = crumbs[i];
            var last = i == crumbs.Count - 1;
            items.Add(Item(i + 2, name, last ? pageUrl : href is null ? null : PageMeta.CanonicalUrl(origin, href)));
        }
        var root = Root("BreadcrumbList");
        root["itemListElement"] = items;
        return Serialize(root);
    }

    /// <summary>
    /// A <c>Person</c> working for the brokerage node; null when no canonical origin is set.
    /// The telephone appears only when verified. Email, descriptions, credentials, awards and ratings are never emitted.
    /// </summary>
    public static string? AgentProfile(string? origin, SiteSettings settings, Agent agent)
    {
        origin = PageMeta.Origin(origin);
        if (origin is null) return null;

        var url = $"{origin}/our-team/{agent.Slug}";
        var person = Root("Person");
        person["@id"] = url + "#person";
        person["name"] = agent.Name;
        if (!string.IsNullOrWhiteSpace(agent.Role)) person["jobTitle"] = agent.Role;
        person["url"] = url;
        if (agent.PhotoMedia is { } photo) person["image"] = origin + MediaImage.Url(photo.FileName, MediaWidths.Default(photo.Width));
        if (agent.PhoneVerified && !string.IsNullOrWhiteSpace(agent.Phone)) person["telephone"] = agent.Phone.Trim();
        var works = new JsonObject { ["@type"] = "RealEstateAgent", ["@id"] = origin + "/#brokerage" };
        if (!string.IsNullOrWhiteSpace(settings.LegalName)) works["name"] = settings.LegalName.Trim();
        works["url"] = origin + "/";
        person["worksFor"] = works;
        return Serialize(person);
    }

    /// <summary>
    /// An <c>Article</c> for a public guide. <c>dateModified</c> is the reviewed date; there is no <c>datePublished</c> (unknown, not invented)
    /// and no image unless the guide has a hero photograph. Null when no origin is set.
    /// </summary>
    public static string? GuideArticle(string? origin, SiteSettings settings, Guide guide)
    {
        origin = PageMeta.Origin(origin);
        if (origin is null) return null;

        var url = PageMeta.CanonicalUrl(origin, guide.Path)!;
        var root = Root("Article");
        root["@id"] = url + "#article";
        if (!string.IsNullOrWhiteSpace(guide.Title)) root["headline"] = guide.Title.Trim();
        if (!string.IsNullOrWhiteSpace(guide.Summary)) root["description"] = guide.Summary.Trim();
        root["mainEntityOfPage"] = url;
        if (guide.ReviewedOn is { } reviewed) root["dateModified"] = reviewed.ToString("yyyy-MM-dd");
        root["author"] = OrganizationRef(origin, settings);
        root["publisher"] = OrganizationRef(origin, settings);
        if (Community.PlacePhotoOk(guide.Page.HeroMedia) && PageMeta.FromMedia(origin, guide.Page.HeroMedia) is { } image) root["image"] = image.Url;
        return Serialize(root);
    }
}
