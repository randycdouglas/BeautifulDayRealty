using System.Text.RegularExpressions;
using BeautifulDay.Web.Data;
using Microsoft.AspNetCore.Identity;

namespace BeautifulDay.Web.Common;

public static class AdminDefaults
{
    public const string Role = "Admin";
    public const string LoginPath = "/account/login";
    public const string Home = "/admin";
    public const string MinimumPasswordMessage = "At least 12 characters.";
    public const int MinimumPasswordLength = 12;
}

public static class AdminHostRules
{
    /// <summary>
    /// <c>/admin</c> and <c>/account</c> answer only on hosts listed in <c>Admin:Hosts</c>; any other host gets the ordinary 404 (ARCHITECTURE section 3).
    /// Admin and account responses are never cached.
    /// </summary>
    public static IApplicationBuilder UseAdminPathRules(this IApplicationBuilder app, IConfiguration config) =>
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path;
            if (path.StartsWithSegments("/admin") || path.StartsWithSegments("/account"))
            {
                var hosts = config.GetSection("Admin:Hosts").GetChildren().Select(c => (c.Value ?? "").Trim()).Where(v => v.Length > 0);
                if (!hosts.Contains(context.Request.Host.Host, StringComparer.OrdinalIgnoreCase))
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    return;
                }
                context.Response.Headers.CacheControl = "no-store";
            }
            await next(context);
        });

    /// <summary>A local path inside the admin area, or <c>/admin</c>. Never an absolute or protocol-relative address.</summary>
    public static string SafeReturnUrl(string? returnUrl)
    {
        if (string.IsNullOrEmpty(returnUrl) || returnUrl.Length > 500 || returnUrl.Any(char.IsControl)) return AdminDefaults.Home;
        if (returnUrl[0] != '/' || (returnUrl.Length > 1 && (returnUrl[1] == '/' || returnUrl[1] == '\\'))) return AdminDefaults.Home;
        var path = returnUrl.Split('?', '#')[0];
        var inside = path == "/admin" || path.StartsWith("/admin/", StringComparison.Ordinal) || path == "/account/password";
        return inside ? returnUrl : AdminDefaults.Home;
    }
}

/// <summary>First admin from <c>Admin:Email</c> / <c>Admin:Password</c> when no admin exists (ARCHITECTURE section 3). Runs after the seed in every environment. Never logs a value.</summary>
public static class AdminBootstrap
{
    public static async Task RunAsync(IServiceProvider services, IConfiguration config)
    {
        await using var scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("BeautifulDay.Web.AdminBootstrap");
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

        if (!await roles.RoleExistsAsync(AdminDefaults.Role))
        {
            await roles.CreateAsync(new IdentityRole(AdminDefaults.Role));
        }
        if ((await users.GetUsersInRoleAsync(AdminDefaults.Role)).Count > 0) return;

        var email = (config["Admin:Email"] ?? "").Trim();
        var password = config["Admin:Password"] ?? "";
        if (email.Length == 0 || password.Length == 0)
        {
            logger.LogWarning("No admin user exists and Admin:Email / Admin:Password are not both set; nobody can sign in to admin.");
            return;
        }

        var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            // Codes only ("PasswordTooShort", "InvalidEmail"), never the values.
            logger.LogError("The first admin could not be created from Admin:Email / Admin:Password: {Codes}.", string.Join(", ", created.Errors.Select(e => e.Code)));
            return;
        }
        await users.AddToRoleAsync(user, AdminDefaults.Role);
        logger.LogInformation("The first admin was created. Remove Admin:Password from the configuration.");
    }
}

/// <summary>Server-side checks for the site settings form (BD section 6 and 7).</summary>
public static partial class SettingsValidator
{
    [GeneratedRegex(@"^[^@\s,;]+@[^@\s,;]+\.[^@\s,;]+$")]
    private static partial Regex EmailShape();

    public static bool IsEmail(string value) => EmailShape().IsMatch(value);

    /// <summary>An <c>https</c> origin: no path, query, fragment, user info or trailing slash.</summary>
    public static bool IsHttpsOrigin(string value)
    {
        if (value.Any(char.IsWhiteSpace) || value.EndsWith('/')) return false;
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0
            && uri.AbsolutePath == "/"
            && value.Equals(uri.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsHttpsUrl(string value) =>
        !value.Any(char.IsWhiteSpace) && Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length > 0 && uri.UserInfo.Length == 0;

    /// <summary>Field name (the form field name, equal to the property name) to message.</summary>
    public static Dictionary<string, string> Validate(SiteSettings s)
    {
        var errors = new Dictionary<string, string>();
        void Required(string field, string value, string label) { if (string.IsNullOrWhiteSpace(value)) errors[field] = $"Enter the {label}."; }
        void Max(string field, string value, int max, string label) { if (value.Length > max && !errors.ContainsKey(field)) errors[field] = $"The {label} must be {max} characters or fewer."; }

        Required(nameof(s.LegalName), s.LegalName, "legal name");
        Required(nameof(s.DisplayName), s.DisplayName, "display name");
        Max(nameof(s.LegalName), s.LegalName, 200, "legal name");
        Max(nameof(s.DisplayName), s.DisplayName, 200, "display name");
        Max(nameof(s.Tagline), s.Tagline, 300, "tagline");
        Max(nameof(s.Street), s.Street, 200, "street");
        Max(nameof(s.City), s.City, 100, "city");
        Max(nameof(s.State), s.State, 50, "state");
        Max(nameof(s.Postal), s.Postal, 20, "postal code");
        Max(nameof(s.Phone), s.Phone, 50, "phone number");
        Max(nameof(s.Email), s.Email, 200, "email address");
        Max(nameof(s.LicenseText), s.LicenseText, 500, "license line");
        Max(nameof(s.EqualHousingText), s.EqualHousingText, 500, "Equal Housing statement");
        Max(nameof(s.PrivacyVersion), s.PrivacyVersion, 50, "privacy version");
        Max(nameof(s.SearchAccountKey), s.SearchAccountKey, 100, "account key");
        Max(nameof(s.AreasServedText), s.AreasServedText, 2000, "areas served");
        Max(nameof(s.HoursText), s.HoursText, 2000, "hours");

        if (s.PhoneVerified && string.IsNullOrWhiteSpace(s.Phone)) errors[nameof(s.PhoneVerified)] = "Enter the phone number before marking it verified.";
        if (s.Email.Length > 0 && !IsEmail(s.Email) && !errors.ContainsKey(nameof(s.Email))) errors[nameof(s.Email)] = "Enter an email address such as name@example.com.";

        if (s.LeadNotifyEmails.Length > 1000) errors[nameof(s.LeadNotifyEmails)] = "The notification addresses must be 1000 characters or fewer.";
        else if (s.LeadNotifyEmails.Length > 0 && NotifyAddresses(s.LeadNotifyEmails).Any(a => !IsEmail(a)))
        {
            errors[nameof(s.LeadNotifyEmails)] = "Enter email addresses separated by commas, such as one@example.com, two@example.com.";
        }

        foreach (var (field, value, label) in new[]
        {
            (nameof(s.FacebookUrl), s.FacebookUrl, "Facebook address"),
            (nameof(s.InstagramUrl), s.InstagramUrl, "Instagram address"),
            (nameof(s.GoogleBusinessProfileUrl), s.GoogleBusinessProfileUrl, "Google Business Profile address"),
        })
        {
            if (value.Length > 300) errors[field] = $"The {label} must be 300 characters or fewer.";
            else if (value.Length > 0 && !IsHttpsUrl(value)) errors[field] = $"The {label} must start with https://.";
        }

        if (s.SearchAccountKey.Length > 0 && !errors.ContainsKey(nameof(s.SearchAccountKey)) && !(s.SearchAccountKey.Length <= 64 && s.SearchAccountKey.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_')))
        {
            errors[nameof(s.SearchAccountKey)] = "The account key may contain only lower-case letters, digits, hyphens and underscores.";
        }
        if (s.SearchBaseUrl.Length > 300) errors[nameof(s.SearchBaseUrl)] = "The search address must be 300 characters or fewer.";
        else if (s.SearchBaseUrl.Length > 0 && !IsHttpsOrigin(s.SearchBaseUrl))
        {
            errors[nameof(s.SearchBaseUrl)] = "Enter an https address with no path, such as https://search.example.com (no slash at the end), or leave it blank to hide every search link.";
        }
        return errors;
    }

    /// <summary>The individual addresses in a notification list (commas, semicolons or line breaks).</summary>
    public static IEnumerable<string> NotifyAddresses(string text) =>
        text.Split([',', ';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public sealed record LaunchGate(string Id, string Title, bool Met, string Detail, string Href);

public sealed record Recommendation(string Title, bool Done, string Href);

/// <summary>
/// The launch gates of BD section 10 (G1 to G8) and the recommended items. What can be read from the data and configuration is
/// read; what only a person can confirm (DNS, certificates, a test email, that the search address answers) says so in the detail.
/// </summary>
public static class LaunchChecklist
{
    /// <summary>Gate G9 (V-5, V-6): the home hero and the three home cards each have a photograph whose <see cref="Media.Source"/> is recorded.</summary>
    public static bool PhotographyReady(IReadOnlyDictionary<string, SitePage> pages)
    {
        bool Known(Media? m) => m is not null && m.Source != MediaSource.Unknown;
        if (!pages.TryGetValue("home", out var home) || !Known(home.HeroMedia)) return false;
        return LiveRoutes.CardPages.All(key => pages.TryGetValue(key, out var page) && Known(page.CardMedia ?? page.HeroMedia));
    }

    public static IReadOnlyList<LaunchGate> Gates(SiteSettings s, IConfiguration config, bool agentApproved = false, bool photographyReady = false, bool? mailConfigured = null)
    {
        var canonical = (config["Site:CanonicalOrigin"] ?? "").Trim();
        var canonicalOk = SettingsValidator.IsHttpsOrigin(canonical.TrimEnd('/')) && !canonical.Contains("localhost", StringComparison.OrdinalIgnoreCase);
        var hasRedirect = config.GetSection("Site:RedirectHosts").GetChildren().Any(c => !string.IsNullOrWhiteSpace(c.Value));
        var hasAdminHost = config.GetSection("Admin:Hosts").GetChildren().Any(c => !string.IsNullOrWhiteSpace(c.Value));
        var mailReady = mailConfigured ?? Email.MailSettings.Evaluate(config, development: false);
        var searchOk = s.SearchBaseUrl.Length == 0 || SettingsValidator.IsHttpsOrigin(s.SearchBaseUrl);

        return
        [
            new("G1", "Brokerage phone entered and marked verified", s.Phone.Length > 0 && s.PhoneVerified,
                "Enter the number and tick \"verified\" only after the owner has confirmed it.", "/admin/settings#Phone"),
            new("G2", "License and brokerage disclosure line", s.LicenseText.Length > 0,
                "Enter the wording the Louisiana Real Estate Commission requires, as supplied by the broker.", "/admin/settings#LicenseText"),
            new("G3", "Privacy policy approved", s.PrivacyVersion.Length > 0,
                "Approve the policy text under Content, then set the privacy version here.", "/admin/settings#PrivacyVersion"),
            new("G4", "Lead notification address and production mail", s.LeadNotifyEmails.Length > 0 && mailReady,
                s.LeadNotifyEmails.Length == 0 ? "Enter the address that should receive new inquiries." : mailReady ? "Mail settings are present. Confirm a test message arrives." : "Mail settings (Email:*) are not in the server configuration, and a test message has not been confirmed.",
                "/admin/settings#LeadNotifyEmails"),
            new("G5", "Karly's profile approved", agentApproved,
                "Add Karly's portrait and approve her profile under Team.", "/admin/team"),
            new("G6", "Domains and canonical address", canonicalOk && hasRedirect && hasAdminHost,
                canonicalOk && hasRedirect && hasAdminHost ? "Configuration is in place. DNS and certificates are confirmed by hand (deployment runbook, sections 1.2 to 1.4)." : "Site:CanonicalOrigin, Site:RedirectHosts and Admin:Hosts are not all set for the live domains.", "/admin"),
            new("G7", "Owner's approval to launch recorded", config.GetValue<bool>("Site:LaunchApproved"),
                "Set by the launch commit (Site:LaunchApproved), never in admin. Do this last.", "/admin"),
            new("G8", "Search address answers, or is cleared", searchOk,
                s.SearchBaseUrl.Length == 0 ? "No search address is set, so the home page button goes to the Buy page and no other search link shows." : "Open the address and confirm it shows the firm's search before launch.", "/admin/settings#SearchBaseUrl"),
            new("G9", "Home photographs in place, with their origin recorded", photographyReady,
                "The home hero and the Buy, Sell and Relocate cards each need a photograph whose source is recorded (not Unknown). Choose them under Pages; record the source under Photos.", "/admin/pages/home"),
        ];
    }

    public static IReadOnlyList<Recommendation> Recommended(SiteSettings s, IReadOnlyDictionary<string, SitePage> pages, IConfiguration config) =>
    [
        new("Public email address", s.Email.Length > 0, "/admin/settings#Email"),
        new("Office hours", s.HoursText.Length > 0, "/admin/settings#HoursText"),
        new("A photograph on the home page", pages.TryGetValue("home", out var home) && home.HeroMediaId is not null, "/admin/pages/home"),
        new("Internal token set on the server (Internal:JobToken)", (config["Internal:JobToken"] ?? "").Length >= 32, "/admin"),
    ];
}
