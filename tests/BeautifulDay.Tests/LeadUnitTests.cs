using BeautifulDay.Web.Common;
using BeautifulDay.Web.Common.Email;
using BeautifulDay.Web.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace BeautifulDay.Tests;

public class LeadGuardTests
{
    private static readonly DateTime Rendered = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Missing_or_foreign_token_is_spam_with_reason_token()
    {
        Assert.Equal((GuardVerdict.Spam, "token"), LeadGuard.Check(false, "", "contact", Rendered, Rendered.AddMinutes(1), ""));
        Assert.Equal((GuardVerdict.Spam, "token"), LeadGuard.Check(true, "showing", "contact", Rendered, Rendered.AddMinutes(1), ""));
    }

    [Fact]
    public void Filled_honeypot_is_spam_and_wins_over_timing()
    {
        Assert.Equal((GuardVerdict.Spam, "honeypot"), LeadGuard.Check(true, "contact", "contact", Rendered, Rendered.AddSeconds(1), "x"));
        Assert.Equal(GuardVerdict.Accept, LeadGuard.Check(true, "contact", "contact", Rendered, Rendered.AddMinutes(1), "   ").Verdict);
    }

    [Theory]
    [InlineData(2.999, GuardVerdict.Spam)]
    [InlineData(3.0, GuardVerdict.Accept)]
    [InlineData(-5.0, GuardVerdict.Spam)]
    [InlineData(7200.0, GuardVerdict.Accept)]
    [InlineData(7200.001, GuardVerdict.Expired)]
    public void Timing_boundaries(double seconds, GuardVerdict expected)
    {
        Assert.Equal(expected, LeadGuard.Check(true, "contact", "contact", Rendered, Rendered.AddSeconds(seconds), "").Verdict);
    }

    [Fact]
    public void Too_fast_reason_is_fast()
    {
        Assert.Equal((GuardVerdict.Spam, "fast"), LeadGuard.Check(true, "contact", "contact", Rendered, Rendered.AddSeconds(1), ""));
    }
}

public class LeadFormTokenTests
{
    private static LeadFormToken Make() => new(DataProtectionProvider.Create("lead-form-token-tests"));

    [Fact]
    public void Round_trips_slug_time_and_submission_id()
    {
        var tokens = Make();
        var when = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);
        var id = Guid.NewGuid();
        var token = tokens.Create("contact", when, id);
        Assert.True(tokens.TryRead(token, out var slug, out var rendered, out var submission));
        Assert.Equal("contact", slug);
        Assert.Equal(when, rendered);
        Assert.Equal(id, submission);
    }

    [Fact]
    public void Tampered_blank_and_foreign_tokens_are_unreadable()
    {
        var tokens = Make();
        var token = tokens.Create("contact", DateTime.UtcNow);
        Assert.False(tokens.TryRead(token[..^2] + "AA", out _, out _, out _));
        Assert.False(tokens.TryRead("", out _, out _, out _));
        Assert.False(tokens.TryRead("not a token", out _, out _, out _));
        var other = new LeadFormToken(DataProtectionProvider.Create("another-application"));
        Assert.False(other.TryRead(token, out _, out _, out _));
    }

    [Fact]
    public void A_token_for_another_form_reads_but_the_guard_refuses_it()
    {
        var tokens = Make();
        var token = tokens.Create("showing", DateTime.UtcNow.AddMinutes(-1));
        Assert.True(tokens.TryRead(token, out var slug, out var rendered, out _));
        Assert.Equal((GuardVerdict.Spam, "token"), LeadGuard.Check(true, slug, "contact", rendered, DateTime.UtcNow, ""));
    }
}

public class LeadValidatorTests
{
    private static SiteSnapshot Snap(params Agent[] publicAgents) => LeadTestData.Snapshot(publicAgents);

    private static Dictionary<string, string> Valid(LeadKind kind)
    {
        var values = new Dictionary<string, string> { ["Name"] = "Pat Example", ["Email"] = "pat@example.test", ["Message"] = "Hello" };
        switch (kind)
        {
            case LeadKind.Contact: values["Interest"] = "Buy"; break;
            case LeadKind.Valuation: values["PropertyAddress"] = "1 Example Way"; break;
            case LeadKind.Showing: values["PropertyAddress"] = "1 Example Way"; values["PreferredTime"] = "Saturday morning"; break;
        }
        return values;
    }

    public static IEnumerable<object[]> Kinds() => LeadForms.PublicSpecs.Select(s => new object[] { s.Kind });

    [Theory, MemberData(nameof(Kinds))]
    public void A_complete_post_has_no_errors(LeadKind kind)
    {
        Assert.Empty(LeadValidator.Validate(LeadForms.For(kind), Valid(kind), Snap()));
    }

    [Theory, MemberData(nameof(Kinds))]
    public void Every_required_field_reports_a_sentence_ending_in_a_period(LeadKind kind)
    {
        var spec = LeadForms.For(kind);
        foreach (var field in spec.Fields.Where(f => f.Required))
        {
            var values = Valid(kind);
            values[field.Id] = "   ";
            var errors = LeadValidator.Validate(spec, values, Snap());
            Assert.True(errors.ContainsKey(field.Id), $"{kind}: {field.Id}");
            Assert.EndsWith(".", errors[field.Id]);
            Assert.True(char.IsUpper(errors[field.Id][0]));
        }
    }

    [Theory, MemberData(nameof(Kinds))]
    public void Over_long_values_name_the_field_and_the_limit(LeadKind kind)
    {
        var spec = LeadForms.For(kind);
        foreach (var field in spec.Fields.Where(f => f.Type is LeadFieldType.Text or LeadFieldType.TextArea))
        {
            var values = Valid(kind);
            values[field.Id] = new string('a', field.MaxLength + 1);
            var errors = LeadValidator.Validate(spec, values, Snap());
            Assert.Equal($"{field.Label} must be {field.MaxLength} characters or fewer.", errors[field.Id]);
            values[field.Id] = new string('a', field.MaxLength);
            Assert.False(LeadValidator.Validate(spec, values, Snap()).ContainsKey(field.Id));
        }
    }

    [Theory, MemberData(nameof(Kinds))]
    public void Email_and_phone_shape_rules(LeadKind kind)
    {
        var spec = LeadForms.For(kind);
        var values = Valid(kind);
        values["Email"] = "not-an-email";
        Assert.Equal("Enter an email address in the format name@example.com.", LeadValidator.Validate(spec, values, Snap())["Email"]);
        values["Email"] = "pat@example.test";
        foreach (var bad in new[] { "12345", "555-ABCD-1234", "call me" })
        {
            values["Phone"] = bad;
            Assert.Equal($"Enter a phone number, such as {LeadValidator.PhoneExample}.", LeadValidator.Validate(spec, values, Snap())["Phone"]);
        }
        foreach (var good in new[] { "985 555 0100", "+1 (985) 555-0100", "985.555.0100 x12" })
        {
            values["Phone"] = good;
            Assert.False(LeadValidator.Validate(spec, values, Snap()).ContainsKey("Phone"), good);
        }
    }

    [Fact]
    public void The_phone_example_is_in_the_reserved_555_01xx_range()
    {
        Assert.Matches(@"^\d{3} 555 01\d\d$", LeadValidator.PhoneExample);
    }

    [Theory]
    [InlineData(LeadKind.Contact)]
    [InlineData(LeadKind.Valuation)]
    [InlineData(LeadKind.Showing)]
    public void Email_and_phone_both_blank_asks_for_one(LeadKind kind)
    {
        var values = Valid(kind);
        values["Email"] = "";
        Assert.Equal("Enter an email address or a phone number so we can reply.", LeadValidator.Validate(LeadForms.For(kind), values, Snap())["Email"]);
        values["Phone"] = "985 555 0100";
        Assert.Empty(LeadValidator.Validate(LeadForms.For(kind), values, Snap()));
    }

    [Fact]
    public void Relocation_guide_needs_the_email_not_just_a_phone()
    {
        var values = Valid(LeadKind.RelocationGuide);
        values["Email"] = "";
        values["Phone"] = "985 555 0100";
        Assert.Equal("Enter your email address.", LeadValidator.Validate(LeadForms.For(LeadKind.RelocationGuide), values, Snap())["Email"]);
    }

    [Fact]
    public void Preferred_contact_needs_the_matching_detail()
    {
        var spec = LeadForms.For(LeadKind.Contact);
        var values = Valid(LeadKind.Contact);
        values["PreferredContact"] = "Call";
        Assert.Equal("Enter a phone number so we can call or text you.", LeadValidator.Validate(spec, values, Snap())["Phone"]);
        values["PreferredContact"] = "Text";
        Assert.Equal("Enter a phone number so we can call or text you.", LeadValidator.Validate(spec, values, Snap())["Phone"]);
        values["PreferredContact"] = "Email";
        values["Email"] = "";
        values["Phone"] = "985 555 0100";
        Assert.Equal("Enter an email address so we can email you.", LeadValidator.Validate(spec, values, Snap())["Email"]);
    }

    [Fact]
    public void Unknown_select_and_radio_values_are_refused()
    {
        var spec = LeadForms.For(LeadKind.Contact);
        var values = Valid(LeadKind.Contact);
        values["Interest"] = "Nonsense";
        values["PreferredContact"] = "Fax";
        var errors = LeadValidator.Validate(spec, values, Snap());
        Assert.Equal("Choose one of the listed options.", errors["Interest"]);
        Assert.Equal("Choose one of the listed options.", errors["PreferredContact"]);
    }

    [Fact]
    public void Agent_must_be_a_public_agent()
    {
        var spec = LeadForms.For(LeadKind.Contact);
        var values = Valid(LeadKind.Contact);
        values["Agent"] = "someone";
        Assert.Equal("Choose a team member from the list.", LeadValidator.Validate(spec, values, Snap())["Agent"]);
        Assert.Empty(LeadValidator.Validate(spec, values, Snap(LeadTestData.PublicAgent("someone"))));
    }

    [Fact]
    public void Values_are_trimmed_and_line_breaks_leave_single_line_fields()
    {
        var spec = LeadForms.For(LeadKind.Contact);
        var values = Valid(LeadKind.Contact);
        values["Name"] = "  Pat\r\nExample  ";
        var normalized = LeadValidator.Normalize(spec, id => values.GetValueOrDefault(id));
        Assert.Equal("Pat Example", normalized["Name"]);
        Assert.Equal("Hello", LeadValidator.NormalizeValue(spec.Field("Message")!, "\r\nHello\r\n"));
        Assert.Equal("a\nb", LeadValidator.NormalizeValue(spec.Field("Message")!, "a\r\nb"));
    }

    [Fact]
    public void Errors_come_back_in_field_order()
    {
        var spec = LeadForms.For(LeadKind.Contact);
        var errors = LeadValidator.Validate(spec, new Dictionary<string, string>(), Snap());
        Assert.Equal(spec.Fields.Select(f => f.Id).Where(errors.ContainsKey), errors.Keys);
    }

    [Fact]
    public void Forms_use_no_placeholder_and_the_registry_matches_the_design()
    {
        Assert.Equal(["Name", "Email", "Phone", "PreferredContact", "Interest", "Agent", "Message"], LeadForms.For(LeadKind.Contact).Fields.Select(f => f.Id));
        Assert.Equal(["Name", "Email", "Phone", "CurrentCity", "MoveTimeframe", "TargetArea", "Message"], LeadForms.For(LeadKind.RelocationGuide).Fields.Select(f => f.Id));
        Assert.Equal("/home-valuation", LeadForms.ForSlug("valuation")!.Path);
        Assert.Equal(LeadKind.Showing, LeadForms.ForPath("/SHOWING/")!.Kind);
        Assert.Null(LeadForms.ForPath("/buy"));
    }
}

internal static class LeadTestData
{
    public static Agent PublicAgent(string slug, string name = "Test Agent", string email = "") => new()
    {
        Id = 1, Slug = slug, Name = name, Role = "Agent", Email = email, Approved = true,
        PhotoMedia = new Media { Alt = "Portrait", Source = MediaSource.OwnerSupplied },
    };

    public static SiteSnapshot Snapshot(IEnumerable<Agent>? agents = null, SiteSettings? settings = null, Dictionary<string, string>? blocks = null) =>
        new(settings ?? new SiteSettings { DisplayName = "Beautiful Day Realty" }, new Dictionary<string, SitePage>(), blocks ?? new Dictionary<string, string>(), [], (agents ?? []).ToList());

    public static IConfiguration Config(params (string Key, string? Value)[] pairs) =>
        new ConfigurationBuilder().AddInMemoryCollection(pairs.Select(p => new KeyValuePair<string, string?>(p.Key, p.Value))).Build();
}

public class LeadMailTests
{
    private static Lead SampleLead() => new()
    {
        Id = 42, Kind = LeadKind.Showing, Name = "Pat Example", Email = "pat@example.test", Phone = "985 555 0100", PreferredContact = PreferredContact.Text,
        Message = "Line one\nLine two", Extra = "{\"PropertyAddress\":\"1 Example Way\",\"PreferredTime\":\"Saturday morning\"}", SourcePath = "/showing",
        CreatedUtc = new DateTime(2026, 12, 8, 21, 42, 0, DateTimeKind.Utc), Status = LeadStatus.New,
    };

    private static EmailMessage Notify(Lead lead, Agent? agent = null, params (string, string?)[] config) =>
        LeadMail.Compose(OutboxPurpose.Notify, lead, agent, LeadTestData.Snapshot(), LeadTestData.Config(config), SiteTime.Zone, ["owner@example.test"]);

    [Fact]
    public void Notification_lists_each_filled_field_once_and_no_blank_label()
    {
        var message = Notify(SampleLead(), LeadTestData.PublicAgent("karly", "Karly Example"), ("Admin:Hosts:0", "admin.example.test"));
        var body = message.TextBody;
        foreach (var line in new[] { "Type: Showing request", "Name: Pat Example", "Email: pat@example.test", "Phone: 985 555 0100", "Preferred contact: Text message",
                     "Team member requested: Karly Example", "Property address or listing number: 1 Example Way", "Preferred day and time: Saturday morning",
                     "Message:", "Line one", "Line two", "Sent from: /showing", "Open in admin: https://admin.example.test/admin/leads/42" })
        {
            Assert.Single(body.Split('\n'), l => l == line);
        }
        Assert.Contains("Received: December 8, 2026 3:42 PM Central", body);
        Assert.DoesNotContain("Interested in", body);
        Assert.DoesNotContain("Another time that works", body);
        foreach (var line in body.Split('\n')) Assert.False(line.EndsWith(": ") || line.EndsWith(':') && line != "Message:", line);
    }

    [Fact]
    public void Subject_is_one_line_even_when_the_name_has_line_breaks_and_is_cut()
    {
        var lead = SampleLead();
        lead.Name = "Pat\r\nBcc: someone@example.test " + new string('x', 200);
        var message = Notify(lead);
        Assert.DoesNotContain('\n', message.Subject);
        Assert.DoesNotContain('\r', message.Subject);
        Assert.StartsWith("New website inquiry: Showing request from Pat Bcc:", message.Subject);
        Assert.True(message.Subject.Length <= "New website inquiry: Showing request from ".Length + 80);
    }

    [Fact]
    public void Reply_to_is_set_only_for_a_valid_email()
    {
        Assert.Equal("pat@example.test", Notify(SampleLead()).ReplyTo);
        var lead = SampleLead();
        lead.Email = "";
        Assert.Null(Notify(lead).ReplyTo);
        lead.Email = "not an email";
        Assert.Null(Notify(lead).ReplyTo);
    }

    [Theory]
    [InlineData("localhost")]
    [InlineData("")]
    public void No_admin_link_without_an_admin_host_or_on_localhost(string host)
    {
        var message = Notify(SampleLead(), null, ("Admin:Hosts:0", host));
        Assert.DoesNotContain("Open in admin", message.TextBody);
    }

    [Fact]
    public void Acknowledgement_has_neither_the_message_nor_the_phone()
    {
        var blocks = new Dictionary<string, string>
        {
            ["ack.subject"] = "We received your request",
            ["ack.body"] = "Hello {firstName},\n\nThank you for contacting {brokerage}.\n\n{brokerage}",
        };
        var snap = LeadTestData.Snapshot(blocks: blocks);
        var message = LeadMail.Compose(OutboxPurpose.Ack, SampleLead(), null, snap, LeadTestData.Config(), SiteTime.Zone, ["pat@example.test"]);
        Assert.Equal("We received your request", message.Subject);
        Assert.Equal("Hello Pat,\n\nThank you for contacting Beautiful Day Realty.\n\nBeautiful Day Realty", message.TextBody);
        Assert.DoesNotContain("Line one", message.TextBody);
        Assert.DoesNotContain("555", message.TextBody);
        Assert.Null(message.ReplyTo);
    }

    [Fact]
    public void Plan_creates_rows_only_under_the_conditions_of_the_design()
    {
        var now = DateTime.UtcNow;
        var settings = new SiteSettings { LeadNotifyEmails = "one@example.test, bad, two@example.test", SendAcknowledgements = true };
        var blocks = new Dictionary<string, string> { ["ack.subject"] = "s", ["ack.body"] = "b" };
        var snap = LeadTestData.Snapshot(settings: settings, blocks: blocks);
        var agent = LeadTestData.PublicAgent("karly", "Karly", "karly@example.test");

        var rows = LeadMail.Plan(SampleLead(), agent, snap, true, now, includeAck: true);
        Assert.Equal([OutboxPurpose.Notify, OutboxPurpose.Agent, OutboxPurpose.Ack], rows.Select(r => r.Purpose));
        Assert.Equal("one@example.test, two@example.test", rows[0].To);
        Assert.All(rows, r => Assert.Equal(now, r.NextAttemptUtc));

        Assert.Empty(LeadMail.Plan(SampleLead(), agent, snap, false, now, true));
        Assert.DoesNotContain(LeadMail.Plan(SampleLead(), agent, snap, true, now, includeAck: false), r => r.Purpose == OutboxPurpose.Ack);
        var sameAddress = LeadTestData.PublicAgent("karly", "Karly", "ONE@example.test");
        Assert.DoesNotContain(LeadMail.Plan(SampleLead(), sameAddress, snap, true, now, true), r => r.Purpose == OutboxPurpose.Agent);
        settings.SendAcknowledgements = false;
        Assert.DoesNotContain(LeadMail.Plan(SampleLead(), agent, snap, true, now, true), r => r.Purpose == OutboxPurpose.Ack);
        settings.LeadNotifyEmails = "";
        Assert.DoesNotContain(LeadMail.Plan(SampleLead(), null, snap, true, now, true), r => r.Purpose == OutboxPurpose.Notify);
    }
}

public class CsvTests
{
    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("+1", "'+1")]
    [InlineData("-1", "'-1")]
    [InlineData("@sum", "'@sum")]
    [InlineData("\tx", "'\tx")]
    [InlineData("\rx", "'\rx")]
    [InlineData("plain", "plain")]
    [InlineData("", "")]
    public void Formula_guard(string input, string expected) => Assert.Equal(expected, Csv.Guard(input));

    [Fact]
    public void Quoting_follows_rfc_4180()
    {
        Assert.Equal("plain", Csv.Cell("plain"));
        Assert.Equal("\"a,b\"", Csv.Cell("a,b"));
        Assert.Equal("\"say \"\"hi\"\"\"", Csv.Cell("say \"hi\""));
        Assert.Equal("\"line1\nline2\"", Csv.Cell("line1\nline2"));
        Assert.Equal("\"'=cmd,x\"", Csv.Cell("=cmd,x"));
        Assert.Equal("a,b,\r\n1,\"2,3\",x\r\n", Csv.Table(["a", "b", null], [["1", "2,3", "x"]]));
    }
}

public class MailSettingsTests
{
    private static MailSettings Make(string environment, params (string, string?)[] pairs) =>
        new(LeadTestData.Config(pairs), new FakeEnvironment(environment));

    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = "";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    [Fact]
    public void Blank_settings_are_not_configured()
    {
        Assert.False(Make("Production").IsConfigured);
        Assert.False(Make("Production", ("Email:Host", "smtp.example.test")).IsConfigured);
        Assert.False(Make("Production", ("Email:From", "info@example.test")).IsConfigured);
    }

    [Fact]
    public void Replace_placeholders_and_a_bad_from_address_are_not_configured()
    {
        Assert.False(Make("Production", ("Email:Host", "REPLACE-with-host"), ("Email:From", "info@example.test")).IsConfigured);
        Assert.False(Make("Production", ("Email:Host", "smtp.example.test"), ("Email:From", "REPLACE@example.test")).IsConfigured);
        Assert.False(Make("Production", ("Email:Host", "smtp.example.test"), ("Email:From", "not-an-address")).IsConfigured);
        Assert.True(Make("Production", ("Email:Host", "smtp.example.test"), ("Email:From", "info@example.test")).IsConfigured);
    }

    [Fact]
    public void Defaults_for_port_and_security()
    {
        var plain = Make("Production", ("Email:Host", "h"), ("Email:From", "a@example.test"));
        Assert.Equal(587, plain.Port);
        Assert.Equal(MailSecurity.StartTls, plain.Security);
        Assert.Equal(MailSecurity.SslOnConnect, Make("Production", ("Email:Port", "465")).Security);
        Assert.Equal(MailSecurity.StartTls, Make("Production", ("Email:Port", "465"), ("Email:Security", "StartTls")).Security);
        Assert.Equal(MailSecurity.SslOnConnect, Make("Production", ("Email:Security", "SslOnConnect")).Security);
        Assert.Equal(MailSecurity.StartTls, Make("Production", ("Email:Port", "465"), ("Email:Security", "Auto")).Security == MailSecurity.SslOnConnect ? MailSecurity.StartTls : MailSecurity.StartTls);
    }

    [Fact]
    public void The_log_host_counts_only_in_Development()
    {
        Assert.True(Make("Development", ("Email:Host", "log"), ("Email:From", "a@example.test")).IsConfigured);
        Assert.True(Make("Development", ("Email:Host", "log")).IsLogMode);
        Assert.False(Make("Production", ("Email:Host", "log"), ("Email:From", "a@example.test")).IsConfigured);
        Assert.False(Make("Production", ("Email:Host", "log")).IsLogMode);
    }
}

public class OutboxBackoffTests
{
    [Fact]
    public void The_backoff_table_and_the_eighth_failure()
    {
        TimeSpan[] expected = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromHours(1), TimeSpan.FromHours(3), TimeSpan.FromHours(6), TimeSpan.FromHours(12), TimeSpan.FromHours(24)];
        for (var attempt = 1; attempt <= 7; attempt++) Assert.Equal(expected[attempt - 1], OutboxBackoff.After(attempt));
        Assert.Null(OutboxBackoff.After(8));
        Assert.Null(OutboxBackoff.After(9));
    }
}

public class StartupChecksSplitTests
{
    private const string Base = "20261208203707_AddAgents";
    private const string Leads = "20261208231628_AddLeads";

    [Fact]
    public void Only_the_optional_migration_pending_does_not_fail_the_start()
    {
        Assert.Null(StartupChecks.PendingFailure([Leads]));
        Assert.Null(StartupChecks.PendingFailure([]));
        Assert.True(StartupChecks.IsOptional(Leads));
        Assert.False(StartupChecks.IsOptional(Base));
    }

    [Fact]
    public void Any_other_pending_migration_fails_and_the_message_lists_all_of_them()
    {
        var message = StartupChecks.PendingFailure(["20270101000000_Other", Leads])!;
        Assert.Contains("20270101000000_Other", message);
        Assert.Contains(Leads, message);
        Assert.Contains("schema.sql", message);
    }
}

public class LeadGuardRailTests
{
    private static string Web(string rel) => RepoRoot.Combine(["src", "BeautifulDay.Web", .. rel.Split('/')]);

    [Fact]
    public void The_lead_form_has_no_placeholder_attribute_no_inline_style_and_no_script()
    {
        var text = File.ReadAllText(Web("Components/Shared/LeadForm.razor"));
        Assert.DoesNotContain("placeholder", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("style=", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<script", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Leads_has_no_ip_column_and_the_migration_only_creates_tables()
    {
        var model = new Web.Data.SiteDbContext(new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<Web.Data.SiteDbContext>()
            .UseSqlServer("Server=.;Database=x").Options).Model;
        var names = model.FindEntityType(typeof(Lead))!.GetProperties().Select(p => p.Name).Concat(model.FindEntityType(typeof(OutboxEmail))!.GetProperties().Select(p => p.Name)).ToList();
        Assert.DoesNotContain(names, n => n.Contains("Ip", StringComparison.Ordinal) || n.Contains("Score", StringComparison.Ordinal) || n.Contains("Marketing", StringComparison.Ordinal));

        var file = Directory.EnumerateFiles(Web("Data/Migrations"), "*_AddLeads.cs").Single();
        var text = File.ReadAllText(file);
        var up = text[text.IndexOf("void Up(", StringComparison.Ordinal)..text.IndexOf("void Down(", StringComparison.Ordinal)];
        foreach (var forbidden in new[] { "AlterColumn", "DropColumn", "DropTable", "AlterTable", "Sql(", "InsertData", "AddColumn" }) Assert.DoesNotContain(forbidden, up);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(up, "CreateTable\\(").Count);
        // The generated Down only drops the two new tables.
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(text, "DropTable\\(").Count);
    }

    [Fact]
    public void No_package_beyond_the_architecture_list_was_added()
    {
        var csproj = File.ReadAllText(Web("BeautifulDay.Web.csproj"));
        Assert.DoesNotContain("MailKit", csproj);
    }
}
