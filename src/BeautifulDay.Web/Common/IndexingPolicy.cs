namespace BeautifulDay.Web.Common;

/// <summary>
/// A response is indexable only in Production, with <c>Site:LaunchApproved</c> true, on the host of <c>Site:CanonicalOrigin</c> (D1.5).
/// Read per call, so the answer always reflects current configuration.
/// </summary>
public sealed class IndexingPolicy(IHostEnvironment env, IConfiguration config)
{
    /// <summary>True when the site is launched: Production with <c>Site:LaunchApproved</c> true (S10 H-9). Says nothing about a particular host.</summary>
    public bool IsLaunched => env.IsProduction() && config.GetValue<bool>("Site:LaunchApproved");

    public bool IsIndexable(string? requestHost)
    {
        if (!IsLaunched) return false;
        return string.Equals(requestHost, CanonicalHost(config), StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(requestHost);
    }

    public bool IsIndexable(HttpContext? context) => context is not null && IsIndexable(context.Request.Host.Host);

    public static string? CanonicalHost(IConfiguration config) =>
        Uri.TryCreate((config["Site:CanonicalOrigin"] ?? "").Trim(), UriKind.Absolute, out var uri) ? uri.Host : null;
}
