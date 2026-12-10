using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Common;

public enum LeadFieldType { Text, Email, Tel, TextArea, Select, Radio }

/// <summary>
/// One form field (S6 section 4.2). <see cref="Id"/> is both the element id and the posted field name. <see cref="Core"/> fields map to
/// <see cref="Lead"/> columns; every other field is stored in <see cref="Lead.Extra"/> under its id.
/// </summary>
public sealed record LeadField(string Id, string Label, LeadFieldType Type, bool Required = false, int MaxLength = 200,
    string? Autocomplete = null, string? InputMode = null, string? Hint = null, IReadOnlyList<(string Value, string Label)>? Options = null, bool Core = false, int Rows = 0);

public sealed record LeadFormSpec(LeadKind Kind, string Slug, string Path, string FormName, IReadOnlyList<LeadField> Fields, string SubmitLabel)
{
    /// <summary>The page block that heads the form.</summary>
    public string HeadlineKey => Path.TrimStart('/') + ".form.headline";

    /// <summary>True for forms visitors fill in on this site. The listing inquiry arrives from the search site and has no page of its own.</summary>
    public bool Public => Path.Length > 0;

    public LeadField? Field(string id) => Fields.FirstOrDefault(f => f.Id == id);
}

/// <summary>The one registry that describes every public form: the component renders from it, the validator validates from it, admin and the CSV label from it.</summary>
public static class LeadForms
{
    public const string AgentFieldId = "Agent";

    private static readonly LeadField Name = new("Name", "Name", LeadFieldType.Text, Required: true, MaxLength: 200, Autocomplete: "name", Core: true);
    private static readonly LeadField Email = new("Email", "Email address", LeadFieldType.Email, MaxLength: 200, Autocomplete: "email", InputMode: "email", Core: true);
    private static readonly LeadField Phone = new("Phone", "Phone number", LeadFieldType.Tel, MaxLength: 50, Autocomplete: "tel", InputMode: "tel", Core: true);
    private static readonly LeadField PreferredContactField = new("PreferredContact", "How should we reach you?", LeadFieldType.Radio, Core: true,
        Options: [("Email", "Email"), ("Call", "Phone call"), ("Text", "Text message")]);
    // Options are the public agents; the component supplies them and omits the field when nobody is public.
    private static readonly LeadField AgentField = new(AgentFieldId, "Is there someone you would like to work with?", LeadFieldType.Select, Core: true);

    private static IReadOnlyList<(string, string)> Choices(params string[] values) =>
        [("", "Choose one"), .. values.Select(v => (v, v))];

    private static readonly IReadOnlyList<LeadFormSpec> All =
    [
        new(LeadKind.Contact, "contact", "/contact", "lead-contact",
        [
            Name, Email, Phone, PreferredContactField,
            new("Interest", "What can we help with?", LeadFieldType.Select, Required: true, Core: true,
                Options: [("", "Choose one"), ("Buy", "Buying a home"), ("Sell", "Selling a home"), ("Relocate", "Relocating to the area"), ("Rentals", "Vacation or short-term rental"), ("Other", "Something else")]),
            AgentField,
            new("Message", "Message", LeadFieldType.TextArea, Required: true, MaxLength: 4000, Core: true, Rows: 6),
        ], "Send message"),
        new(LeadKind.Valuation, "valuation", "/home-valuation", "lead-valuation",
        [
            Name, Email, Phone, PreferredContactField,
            new("PropertyAddress", "Property address", LeadFieldType.Text, Required: true, MaxLength: 300, Autocomplete: "street-address"),
            new("Beds", "Bedrooms", LeadFieldType.Select, Options: [("", "Choose one"), ("1", "1"), ("2", "2"), ("3", "3"), ("4", "4"), ("5+", "5 or more")]),
            new("Baths", "Bathrooms", LeadFieldType.Select, Options: [("", "Choose one"), ("1", "1"), ("1.5", "1.5"), ("2", "2"), ("2.5", "2.5"), ("3", "3"), ("3.5", "3.5"), ("4+", "4 or more")]),
            new("Condition", "Condition", LeadFieldType.Select, Options: Choices("Move-in ready", "Needs some updates", "Needs major repairs", "Not sure")),
            new("Timeline", "When are you thinking of selling?", LeadFieldType.Select, Options: Choices("As soon as possible", "Within 3 months", "3 to 6 months", "6 to 12 months", "Just curious for now")),
            new("Message", "Anything else we should know?", LeadFieldType.TextArea, MaxLength: 4000, Core: true, Rows: 6),
        ], "Request valuation"),
        new(LeadKind.Showing, "showing", "/showing", "lead-showing",
        [
            Name, Email, Phone, PreferredContactField,
            new("PropertyAddress", "Property address or listing number", LeadFieldType.Text, Required: true, MaxLength: 300, Autocomplete: "off"),
            new("PreferredTime", "Preferred day and time", LeadFieldType.Text, Required: true, MaxLength: 200, Hint: "For example: Saturday morning, or any weekday after 5."),
            new("AlternateTime", "Another time that works", LeadFieldType.Text, MaxLength: 200),
            AgentField,
            new("Message", "Notes", LeadFieldType.TextArea, MaxLength: 4000, Core: true, Rows: 6),
        ], "Request showing"),
        new(LeadKind.RelocationGuide, "relocation-guide", "/relocation-guide", "lead-relocation-guide",
        [
            Name,
            Email with { Required = true },
            Phone,
            new("CurrentCity", "Where are you moving from?", LeadFieldType.Text, MaxLength: 200, Autocomplete: "address-level2"),
            new("MoveTimeframe", "When do you plan to move?", LeadFieldType.Select, Options: Choices("Within 3 months", "3 to 6 months", "6 to 12 months", "More than a year", "Not sure yet")),
            new("TargetArea", "Areas you are considering", LeadFieldType.Text, MaxLength: 200),
            new("Message", "Questions for us", LeadFieldType.TextArea, MaxLength: 4000, Core: true, Rows: 6),
        ], "Request the guide"),
        // Arrives from the search site through /internal/leads/listing (docs/contracts/LEAD_INTAKE_CONTRACT.md). No page, so no path.
        new(LeadKind.Listing, "listing", "", "lead-listing",
        [
            Name, Email, Phone,
            new("Message", "Message", LeadFieldType.TextArea, MaxLength: 4000, Core: true, Rows: 6),
            new("Request", "Request", LeadFieldType.Text, MaxLength: 40),
            new("ListingAddress", "Property address", LeadFieldType.Text, MaxLength: 300),
            new("ListingNumber", "MLS number", LeadFieldType.Text, MaxLength: 40),
            new("ListingPrice", "Price", LeadFieldType.Text, MaxLength: 40),
            new("ListingStatus", "Status", LeadFieldType.Text, MaxLength: 24),
            new("ListingUrl", "Listing page", LeadFieldType.Text, MaxLength: 500),
            new("PreferredTime", "Preferred day and time", LeadFieldType.Text, MaxLength: 200),
        ], ""),
    ];

    /// <summary>Every form, including the intake-only listing inquiry (admin filters and labels use this).</summary>
    public static IReadOnlyList<LeadFormSpec> Specs => All;

    /// <summary>The forms with a page on this site.</summary>
    public static IReadOnlyList<LeadFormSpec> PublicSpecs { get; } = All.Where(s => s.Public).ToList();

    public static LeadFormSpec For(LeadKind kind) => All.First(s => s.Kind == kind);

    /// <summary>The form served at a request path (case-insensitive, no trailing slash), or null.</summary>
    public static LeadFormSpec? ForPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        var trimmed = path.Length > 1 ? path.TrimEnd('/') : path;
        return PublicSpecs.FirstOrDefault(s => string.Equals(s.Path, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The form with this thank-you slug (<c>contact</c>, <c>valuation</c>, <c>showing</c>, <c>relocation-guide</c>), or null.</summary>
    public static LeadFormSpec? ForSlug(string? slug) => PublicSpecs.FirstOrDefault(s => string.Equals(s.Slug, slug, StringComparison.Ordinal));

    /// <summary>Human label for a lead type.</summary>
    public static string KindLabel(LeadKind kind) => kind switch
    {
        LeadKind.Contact => "Contact message",
        LeadKind.Valuation => "Home valuation request",
        LeadKind.Showing => "Showing request",
        LeadKind.RelocationGuide => "Relocation guide request",
        LeadKind.Listing => "Listing inquiry",
        _ => kind.ToString(),
    };

    public static string InterestLabel(LeadInterest interest) => interest switch
    {
        LeadInterest.Buy => "Buying a home",
        LeadInterest.Sell => "Selling a home",
        LeadInterest.Relocate => "Relocating to the area",
        LeadInterest.Rentals => "Vacation or short-term rental",
        LeadInterest.Other => "Something else",
        _ => "",
    };

    public static string PreferredContactLabel(PreferredContact contact) => contact switch
    {
        PreferredContact.Email => "Email",
        PreferredContact.Call => "Phone call",
        PreferredContact.Text => "Text message",
        _ => "",
    };

    /// <summary>The label of an <see cref="Lead.Extra"/> field of this form, or the id itself when the form no longer has it.</summary>
    public static string ExtraLabel(LeadKind kind, string id) => For(kind).Field(id)?.Label ?? id;

    /// <summary>The ordered Extra entries of a lead: (label, value), in form order, unknown ids last.</summary>
    public static IReadOnlyList<(string Label, string Value)> ExtraEntries(Lead lead)
    {
        var values = ParseExtra(lead.Extra);
        var spec = For(lead.Kind);
        var ordered = new List<(string, string)>();
        foreach (var field in spec.Fields.Where(f => !f.Core))
        {
            if (values.Remove(field.Id, out var value) && value.Length > 0) ordered.Add((field.Label, value));
        }
        foreach (var (id, value) in values)
        {
            if (value.Length > 0) ordered.Add((id, value));
        }
        return ordered;
    }

    /// <summary>Like <see cref="ExtraEntries"/> but with the field id, so a page can treat one field (the listing page link) differently.</summary>
    public static IReadOnlyList<(string Id, string Label, string Value)> ExtraEntriesWithIds(Lead lead)
    {
        var values = ParseExtra(lead.Extra);
        var spec = For(lead.Kind);
        var ordered = new List<(string, string, string)>();
        foreach (var field in spec.Fields.Where(f => !f.Core))
        {
            if (values.Remove(field.Id, out var value) && value.Length > 0) ordered.Add((field.Id, field.Label, value));
        }
        foreach (var (id, value) in values)
        {
            if (value.Length > 0) ordered.Add((id, id, value));
        }
        return ordered;
    }

    public static Dictionary<string, string> ParseExtra(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new();
        }
        catch (System.Text.Json.JsonException)
        {
            return new();
        }
    }
}
