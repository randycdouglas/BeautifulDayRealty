using System.Net;
using System.Net.Mail;
using System.Text;
using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Common.Email;

/// <summary>A plain-text message. <paramref name="Purpose"/> is for the development log only.</summary>
public sealed record EmailMessage(IReadOnlyList<string> To, string Subject, string TextBody, string? ReplyTo, string Purpose = "message");

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct);
}

/// <summary>
/// Sends through <see cref="SmtpClient"/> (the owner chose no new package, S6 L-9 fallback): STARTTLS on the configured port, normally 587.
/// Implicit TLS (port 465) is not supported by <see cref="SmtpClient"/>; a send then fails with a message that says so.
/// With <c>Email:Host = log</c> in Development it only logs.
/// </summary>
public sealed class SmtpEmailSender(MailSettings settings, SiteContent content, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    public async Task SendAsync(EmailMessage message, CancellationToken ct)
    {
        if (settings.IsLogMode)
        {
            logger.LogInformation("Mail (log mode): would send {Purpose} to {Count} recipient(s).", message.Purpose, message.To.Count);
            return;
        }
        if (!settings.IsConfigured) throw new InvalidOperationException("Mail is not configured.");
        if (settings.Security == MailSecurity.SslOnConnect)
        {
            throw new NotSupportedException("Implicit TLS (SslOnConnect, usually port 465) is not supported. Use port 587 with StartTls.");
        }

        var snap = await content.GetAsync(ct);
        var fromName = settings.FromName ?? snap.Settings.DisplayName;
        using var mail = new MailMessage
        {
            From = new MailAddress(settings.From, SingleLine(fromName), Encoding.UTF8),
            Subject = SingleLine(message.Subject),
            SubjectEncoding = Encoding.UTF8,
            Body = message.TextBody,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = false,
        };
        foreach (var to in message.To) mail.To.Add(new MailAddress(to));
        if (!string.IsNullOrWhiteSpace(message.ReplyTo)) mail.ReplyToList.Add(new MailAddress(message.ReplyTo));

        using var client = new SmtpClient(settings.Host, settings.Port)
        {
            EnableSsl = true,
            Timeout = (int)Timeout.TotalMilliseconds,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
        };
        if (settings.User.Length > 0) client.Credentials = new NetworkCredential(settings.User, settings.Password);
        await client.SendMailAsync(mail, ct);
    }

    private static string SingleLine(string text) => string.Concat(text.Where(c => !char.IsControl(c))).Trim();
}
