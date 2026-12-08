using BeautifulDay.Web.Data;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Web.Components.Admin;

/// <summary>
/// Base for every admin page (static SSR, plain forms): form values are read straight from the posted form, validation is server-side,
/// and a successful save redirects back with <c>?saved=1</c> (Post/Redirect/Get). Every admin page also carries
/// <c>[Authorize(Roles = "Admin")]</c> (a guard test enforces it).
/// </summary>
public abstract class AdminPageBase : ComponentBase
{
    [Inject] protected IDbContextFactory<SiteDbContext> Factory { get; set; } = default!;
    [Inject] protected SiteContent Content { get; set; } = default!;
    [Inject] protected NavigationManager Nav { get; set; } = default!;
    [CascadingParameter] protected HttpContext? Http { get; set; }

    [SupplyParameterFromQuery(Name = "saved")] public string? Saved { get; set; }

    /// <summary>Field name (equal to the element id) to message.</summary>
    protected Dictionary<string, string> Errors { get; } = new();

    protected string? Err(string field) => Errors.GetValueOrDefault(field);

    protected bool JustSaved => Saved == "1";

    protected IFormCollection Form => Http is not null && Http.Request.HasFormContentType ? Http.Request.Form : FormCollection.Empty;

    /// <summary>A single-line value, trimmed.</summary>
    protected string F(string name) => Form[name].ToString().Trim();

    /// <summary>A multi-line value with line breaks normalized to <c>\n</c> and the ends trimmed.</summary>
    protected string FText(string name) => NormalizeText(Form[name].ToString());

    protected bool Checked(string name) => Form.ContainsKey(name);

    public static string NormalizeText(string? value) => (value ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Trim();

    protected void RedirectSaved(string path) => Nav.NavigateTo(path + (path.Contains('?') ? "&" : "?") + "saved=1");
}
