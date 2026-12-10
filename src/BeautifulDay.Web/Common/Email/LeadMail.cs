using System.Globalization;
using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Common.Email;

/// <summary>Composes the plain-text mail for a lead and decides which outbox rows a new lead gets (S6 sections 6.2 and 6.3). Pure.</summary>
public static class LeadMail
{
    public static EmailMessage Compose(OutboxPurpose purpose, Lead lead, Agent? agent, SiteSnapshot snap, IConfiguration config, TimeZoneInfo zone, IReadOnlyList<string> to)
    {
        if (purpose == OutboxPurpose.Ack)
        {
            var firstName = lead.Name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
            string Fill(string? text) => (text ?? "").Replace("{firstName}", firstName).Replace("{brokerage}", snap.Settings.DisplayName);
            return new EmailMessage(to, OneLine(Fill(snap.Block("ack.subject")), 200), Fill(snap.Block("ack.body")), null, "acknowledgement");
        }

        var name = OneLine(lead.Name, 80);
        var subject = lead.Kind == LeadKind.Listing
            ? $"New listing inquiry from {name}: {ListingSubject(lead)}"
            : $"New website inquiry: {LeadForms.KindLabel(lead.Kind)} from {name}";
        var lines = new List<string> { "A new inquiry arrived through the website.", "" };
        void Line(string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value)) lines.Add($"{label}: {OneLine(value, 1000)}");
        }
        Line("Type", LeadForms.KindLabel(lead.Kind));
        Line("Received", SiteTime.Long(lead.CreatedUtc, zone));
        Line("Name", lead.Name);
        Line("Email", lead.Email);
        Line("Phone", lead.Phone);
        Line("Preferred contact", LeadForms.PreferredContactLabel(lead.PreferredContact));
        Line("Interested in", LeadForms.InterestLabel(lead.Interest));
        Line("Team member requested", agent?.Name);
        foreach (var (label, value) in LeadForms.ExtraEntries(lead)) Line(label, value);
        if (!string.IsNullOrWhiteSpace(lead.Message))
        {
            lines.Add("");
            lines.Add("Message:");
            lines.Add(lead.Message);
        }
        lines.Add("");
        Line("Sent from", lead.SourcePath);
        var adminHost = AdminHost(config);
        if (adminHost is not null) lines.Add($"Open in admin: https://{adminHost}/admin/leads/{lead.Id.ToString(CultureInfo.InvariantCulture)}");

        var replyTo = lead.Email.Length > 0 && SettingsValidator.IsEmail(lead.Email) && !lead.Email.Any(char.IsControl) ? lead.Email : null;
        return new EmailMessage(to, subject, string.Join("\n", lines) + "\n", replyTo, purpose == OutboxPurpose.Agent ? "agent notification" : "notification");
    }

    /// <summary>The property address of a listing inquiry, or its MLS number when the address is withheld.</summary>
    private static string ListingSubject(Lead lead)
    {
        var extra = LeadForms.ParseExtra(lead.Extra);
        var address = extra.GetValueOrDefault("ListingAddress", "");
        return OneLine(address.Length > 0 ? address : "MLS " + extra.GetValueOrDefault("ListingNumber", ""), 200);
    }

    /// <summary>The first <c>Admin:Hosts</c> entry, unless there is none or it is localhost.</summary>
    public static string? AdminHost(IConfiguration config)
    {
        var host = config.GetSection("Admin:Hosts").GetChildren().Select(c => (c.Value ?? "").Trim()).FirstOrDefault(v => v.Length > 0);
        return host is null || host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ? null : host;
    }

    /// <summary>Control characters removed, runs of white space collapsed, cut to <paramref name="max"/> characters.</summary>
    public static string OneLine(string? text, int max)
    {
        var clean = string.Join(' ', string.Concat((text ?? "").Select(c => char.IsControl(c) ? ' ' : c)).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return clean.Length > max ? clean[..max] : clean;
    }

    /// <summary>
    /// The outbox rows for a lead (S6 section 6.2): none unless mail is configured and the lead is not spam. <c>Notify</c> to the configured addresses,
    /// <c>Agent</c> to the chosen agent when her address is valid and not already a recipient, <c>Ack</c> to the visitor when acknowledgements are on and the text exists.
    /// </summary>
    public static List<OutboxEmail> Plan(Lead lead, Agent? agent, SiteSnapshot snap, bool mailConfigured, DateTime nowUtc, bool includeAck)
    {
        var rows = new List<OutboxEmail>();
        if (!mailConfigured || lead.Status == LeadStatus.Spam) return rows;

        var notify = SettingsValidator.NotifyAddresses(snap.Settings.LeadNotifyEmails).Where(SettingsValidator.IsEmail).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (notify.Count > 0) rows.Add(Row(OutboxPurpose.Notify, notify));

        var agentEmail = agent?.Email.Trim() ?? "";
        if (agentEmail.Length > 0 && SettingsValidator.IsEmail(agentEmail) && !notify.Contains(agentEmail, StringComparer.OrdinalIgnoreCase))
        {
            rows.Add(Row(OutboxPurpose.Agent, [agentEmail]));
        }

        if (includeAck && snap.Settings.SendAcknowledgements && lead.Email.Length > 0 && SettingsValidator.IsEmail(lead.Email)
            && snap.Block("ack.subject") is not null && snap.Block("ack.body") is not null)
        {
            rows.Add(Row(OutboxPurpose.Ack, [lead.Email]));
        }
        return rows;

        OutboxEmail Row(OutboxPurpose purpose, IEnumerable<string> to) => new() { Purpose = purpose, To = string.Join(", ", to), NextAttemptUtc = nowUtc };
    }
}
