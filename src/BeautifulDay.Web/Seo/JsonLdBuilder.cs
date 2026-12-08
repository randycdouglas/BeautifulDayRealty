using System.Text.Json;
using System.Text.Json.Nodes;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Seo;

/// <summary>
/// Structured data (BD section 7). S4 holds the agent profile graph only; S10 adds the brokerage node and the rest to this class.
/// Built from JSON objects with the default encoder (which escapes angle brackets and ampersands), never by string concatenation.
/// </summary>
public static class JsonLdBuilder
{
    /// <summary>
    /// A <c>Person</c> (working for the brokerage node) plus a <c>BreadcrumbList</c>, as one JSON string; null when no canonical origin is set.
    /// The telephone appears only when verified. Email, descriptions, credentials, awards and ratings are never emitted.
    /// </summary>
    public static string? AgentProfile(string? origin, SiteSettings settings, Agent agent)
    {
        origin = (origin ?? "").Trim().TrimEnd('/');
        if (origin.Length == 0) return null;

        var url = $"{origin}/our-team/{agent.Slug}";
        var person = new JsonObject
        {
            ["@type"] = "Person",
            ["@id"] = url + "#person",
            ["name"] = agent.Name,
        };
        if (!string.IsNullOrWhiteSpace(agent.Role)) person["jobTitle"] = agent.Role;
        person["url"] = url;
        if (agent.PhotoMedia is { } photo) person["image"] = origin + MediaImage.Url(photo.FileName, MediaWidths.Default(photo.Width));
        if (agent.PhoneVerified && !string.IsNullOrWhiteSpace(agent.Phone)) person["telephone"] = agent.Phone.Trim();
        var works = new JsonObject { ["@type"] = "RealEstateAgent", ["@id"] = origin + "/#brokerage" };
        if (!string.IsNullOrWhiteSpace(settings.LegalName)) works["name"] = settings.LegalName;
        works["url"] = origin + "/";
        person["worksFor"] = works;

        JsonObject Item(int position, string name, string item) => new() { ["@type"] = "ListItem", ["position"] = position, ["name"] = name, ["item"] = item };
        var crumbs = new JsonObject
        {
            ["@type"] = "BreadcrumbList",
            ["itemListElement"] = new JsonArray(Item(1, "Home", origin + "/"), Item(2, "Our Team", origin + "/our-team"), Item(3, agent.Name, url)),
        };

        var root = new JsonObject { ["@context"] = "https://schema.org", ["@graph"] = new JsonArray(person, crumbs) };
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
    }
}
