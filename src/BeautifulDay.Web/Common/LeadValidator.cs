using System.Text.RegularExpressions;
using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Common;

/// <summary>Normalizes and validates the values posted to one public form (S6 section 4.2). Pure; messages say how to fix the problem.</summary>
public static partial class LeadValidator
{
    /// <summary>A reserved 555-01xx number, never the firm's own.</summary>
    public const string PhoneExample = "985 555 0100";

    private static readonly Dictionary<string, string> RequiredMessages = new()
    {
        ["Name"] = "Enter your name.",
        ["Email"] = "Enter your email address.",
        ["PropertyAddress"] = "Enter the property address.",
        ["Interest"] = "Choose what we can help with.",
        ["Message"] = "Enter a message.",
        ["PreferredTime"] = "Enter your preferred day and time.",
    };

    [GeneratedRegex(@"[\r\n  ]+")]
    private static partial Regex LineBreaks();

    [GeneratedRegex(@"[\p{Cc}\p{Cf}-[\r\n\t]]")]
    private static partial Regex Controls();

    [GeneratedRegex(@"^[0-9 +\-().xX]+$")]
    private static partial Regex PhoneChars();

    /// <summary>Trims values, removes line breaks from single-line fields and normalizes text areas. Returns every field of the form, blank when absent.</summary>
    public static Dictionary<string, string> Normalize(LeadFormSpec spec, Func<string, string?> raw)
    {
        var values = new Dictionary<string, string>();
        foreach (var field in spec.Fields) values[field.Id] = NormalizeValue(field, raw(field.Id));
        return values;
    }

    public static string NormalizeValue(LeadField field, string? value)
    {
        value ??= "";
        if (field.Type == LeadFieldType.TextArea)
        {
            return Controls().Replace(Components.Admin.AdminPageBase.NormalizeText(value), "");
        }
        return Controls().Replace(LineBreaks().Replace(value, " "), "").Trim();
    }

    /// <summary>Field id to message, in field order. Empty when the values are acceptable.</summary>
    public static Dictionary<string, string> Validate(LeadFormSpec spec, IReadOnlyDictionary<string, string> posted, SiteSnapshot snap)
    {
        var values = new Dictionary<string, string>();
        foreach (var field in spec.Fields) values[field.Id] = NormalizeValue(field, posted.GetValueOrDefault(field.Id));
        var found = new Dictionary<string, string>();
        void Add(string id, string message) => found.TryAdd(id, message);

        foreach (var field in spec.Fields)
        {
            var value = values[field.Id];
            if (value.Length == 0)
            {
                if (field.Required) Add(field.Id, RequiredMessages.GetValueOrDefault(field.Id) ?? $"Enter {field.Label.ToLowerInvariant()}.");
                continue;
            }
            if (field.Type is LeadFieldType.Text or LeadFieldType.Email or LeadFieldType.Tel or LeadFieldType.TextArea && value.Length > field.MaxLength)
            {
                Add(field.Id, $"{field.Label} must be {field.MaxLength} characters or fewer.");
                continue;
            }
            switch (field.Id)
            {
                case "Email" when !SettingsValidator.IsEmail(value):
                    Add(field.Id, "Enter an email address in the format name@example.com.");
                    break;
                case "Phone" when !IsPhone(value):
                    Add(field.Id, $"Enter a phone number, such as {PhoneExample}.");
                    break;
                case LeadForms.AgentFieldId when snap.PublicAgent(value) is null:
                    Add(field.Id, "Choose a team member from the list.");
                    break;
            }
            if (field.Id != LeadForms.AgentFieldId && field.Type is LeadFieldType.Select or LeadFieldType.Radio
                && field.Options is { } options && !options.Any(o => o.Value == value))
            {
                Add(field.Id, "Choose one of the listed options.");
            }
        }

        // Cross-field rules.
        var email = values.GetValueOrDefault("Email", "");
        var phone = values.GetValueOrDefault("Phone", "");
        var preferred = values.GetValueOrDefault("PreferredContact", "");
        var hasPreferredRule = false;
        if (preferred == "Email" && email.Length == 0)
        {
            Add("Email", "Enter an email address so we can email you.");
            hasPreferredRule = true;
        }
        if (preferred is "Call" or "Text" && phone.Length == 0)
        {
            Add("Phone", "Enter a phone number so we can call or text you.");
            hasPreferredRule = true;
        }
        if (spec.Kind != LeadKind.RelocationGuide && email.Length == 0 && phone.Length == 0 && !hasPreferredRule)
        {
            Add("Email", "Enter an email address or a phone number so we can reply.");
        }

        var ordered = new Dictionary<string, string>();
        foreach (var field in spec.Fields)
        {
            if (found.TryGetValue(field.Id, out var message)) ordered[field.Id] = message;
        }
        return ordered;
    }

    /// <summary>At least seven digits and no character other than digits, space, + - ( ) . and x.</summary>
    public static bool IsPhone(string value) => PhoneChars().IsMatch(value) && value.Count(char.IsAsciiDigit) >= 7;
}
