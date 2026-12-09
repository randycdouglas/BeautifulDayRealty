using BeautifulDay.Web.Themes;
using Microsoft.AspNetCore.Components;

namespace BeautifulDay.Web.Components.Shared;

/// <summary>
/// Base of the presentational shared components a theme may replace (see <see cref="ThemedComponents.Overridable"/>). The replacement
/// inherits the component, so parameters and logic are shared; only the markup differs. The lookup uses the exact runtime type, so a
/// replacement never dispatches again.
/// </summary>
public abstract class ThemedComponentBase : ComponentBase
{
    [Inject] private ThemeContext Theme { get; set; } = default!;

    protected Dictionary<string, object?> Forwarded { get; private set; } = [];

    /// <summary>The active theme's replacement for this exact component type, or null (render the built-in markup).</summary>
    protected Type? ThemeOverride => Theme.Current.Overrides.GetValueOrDefault(GetType());

    public override Task SetParametersAsync(ParameterView parameters)
    {
        Forwarded = parameters.ToDictionary().ToDictionary(p => p.Key, p => (object?)p.Value);
        return base.SetParametersAsync(parameters);
    }
}
