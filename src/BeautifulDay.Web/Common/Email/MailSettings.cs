namespace BeautifulDay.Web.Common.Email;

public enum MailSecurity { StartTls, SslOnConnect }

/// <summary>
/// Mail server settings read from configuration on every use (S6 section 6.1): the server's <c>appsettings.Local.json</c> reloads on change,
/// so filling it in needs neither a redeploy nor a restart. Mail is never a startup check. <see cref="User"/> and <see cref="Password"/> are never shown or logged.
/// </summary>
public sealed class MailSettings(IConfiguration config, IHostEnvironment env)
{
    public string Host => (config["Email:Host"] ?? "").Trim();
    public int Port => int.TryParse(config["Email:Port"], out var port) && port is > 0 and <= 65535 ? port : 587;
    public string User => (config["Email:User"] ?? "").Trim();
    public string Password => config["Email:Password"] ?? "";
    public string From => (config["Email:From"] ?? "").Trim();
    public string? FromName => string.IsNullOrWhiteSpace(config["Email:FromName"]) ? null : config["Email:FromName"]!.Trim();

    public MailSecurity Security => Resolve(config, Port);

    /// <summary><c>Email:Host = log</c> in Development: a sender that logs and succeeds. In any other environment the value counts as not configured.</summary>
    public bool IsLogMode => env.IsDevelopment() && Host.Equals("log", StringComparison.OrdinalIgnoreCase);

    public bool IsConfigured => Evaluate(config, env.IsDevelopment());

    /// <summary>Host and From are filled, From is an email address, and neither holds a REPLACE placeholder.</summary>
    public static bool Evaluate(IConfiguration config, bool development)
    {
        var host = (config["Email:Host"] ?? "").Trim();
        var from = (config["Email:From"] ?? "").Trim();
        if (host.Length == 0 || from.Length == 0) return false;
        if (host.Contains("REPLACE", StringComparison.OrdinalIgnoreCase) || from.Contains("REPLACE", StringComparison.OrdinalIgnoreCase)) return false;
        if (!SettingsValidator.IsEmail(from)) return false;
        if (host.Equals("log", StringComparison.OrdinalIgnoreCase)) return development;
        return true;
    }

    /// <summary><c>SslOnConnect</c> on port 465, otherwise <c>StartTls</c>, unless <c>Email:Security</c> says otherwise. <c>Auto</c> means the default.</summary>
    public static MailSecurity Resolve(IConfiguration config, int port)
    {
        var text = (config["Email:Security"] ?? "").Trim();
        if (text.Equals("StartTls", StringComparison.OrdinalIgnoreCase)) return MailSecurity.StartTls;
        if (text.Equals("SslOnConnect", StringComparison.OrdinalIgnoreCase)) return MailSecurity.SslOnConnect;
        return port == 465 ? MailSecurity.SslOnConnect : MailSecurity.StartTls;
    }
}
