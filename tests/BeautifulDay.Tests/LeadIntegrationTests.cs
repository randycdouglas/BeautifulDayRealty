using System.Net;
using System.Text;
using System.Text.Json;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Common.Email;
using BeautifulDay.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

internal static class LeadSamples
{
    public record Sample(string Path, string FormName, string Slug, LeadKind Kind, Dictionary<string, string?> Values, string[] ExtraKeys);

    public static string Unique() => "Pat " + Guid.NewGuid().ToString("N")[..10];

    public static Sample For(LeadKind kind, string name)
    {
        var common = new Dictionary<string, string?> { ["Name"] = name };
        switch (kind)
        {
            case LeadKind.Contact:
                common["Email"] = "pat@example.test"; common["Phone"] = "985 555 0100"; common["PreferredContact"] = "Email"; common["Interest"] = "Buy"; common["Message"] = "Hello there";
                return new("/contact", "lead-contact", "contact", kind, common, []);
            case LeadKind.Valuation:
                common["Email"] = "pat@example.test"; common["PropertyAddress"] = "1 Example Way"; common["Beds"] = "3"; common["Baths"] = "2"; common["Condition"] = "Move-in ready"; common["Timeline"] = "Within 3 months"; common["Message"] = "Notes here";
                return new("/home-valuation", "lead-valuation", "valuation", kind, common, ["PropertyAddress", "Beds", "Baths", "Condition", "Timeline"]);
            case LeadKind.Showing:
                common["Phone"] = "985 555 0100"; common["PreferredContact"] = "Call"; common["PropertyAddress"] = "2 Example Way"; common["PreferredTime"] = "Saturday morning"; common["AlternateTime"] = "Sunday afternoon";
                return new("/showing", "lead-showing", "showing", kind, common, ["PropertyAddress", "PreferredTime", "AlternateTime"]);
            default:
                common["Email"] = "pat@example.test"; common["CurrentCity"] = "Example City"; common["MoveTimeframe"] = "3 to 6 months"; common["TargetArea"] = "Houma"; common["Message"] = "Questions";
                return new("/relocation-guide", "lead-relocation-guide", "relocation-guide", kind, common, ["CurrentCity", "MoveTimeframe", "TargetArea"]);
        }
    }

    public static TheoryData<LeadKind> Kinds()
    {
        var data = new TheoryData<LeadKind>();
        foreach (var kind in LeadForms.PublicSpecs.Select(s => s.Kind)) data.Add(kind);
        return data;
    }
}

public class LeadPostTests(LeadSiteFactory factory) : IClassFixture<LeadSiteFactory>
{
    public static TheoryData<LeadKind> Kinds => LeadSamples.Kinds();

    [Theory, MemberData(nameof(Kinds))]
    public async Task A_valid_post_stores_one_lead_with_everything_and_redirects_without_any_lead_value(LeadKind kind)
    {
        var name = LeadSamples.Unique();
        var sample = LeadSamples.For(kind, name);
        var session = AdminSession.Anonymous(factory);

        // The campaign link the visitor arrived by.
        var landing = await session.GetDocAsync(sample.Path + "?utm_source=newsletter&utm_medium=email&utm_campaign=spring-sale");
        factory.Clock.Advance(TimeSpan.FromSeconds(5));
        var form = landing.QuerySelectorAll("form").OfType<IHtmlFormElement>().Single(f => f.QuerySelector("input[name=_handler]")?.GetAttribute("value") == sample.FormName);
        var response = await session.PostFormAsync(form, sample.Path, sample.Values);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = AdminSession.Location(response)!;
        Assert.Equal($"/thanks/{sample.Slug}", location);
        Assert.DoesNotContain(name, location);

        var lead = Assert.Single(await factory.LeadsNamedAsync(name));
        Assert.Equal(kind, lead.Kind);
        Assert.Equal(LeadStatus.New, lead.Status);
        Assert.Equal(sample.Path, lead.SourcePath);
        Assert.Equal("newsletter", lead.UtmSource);
        Assert.Equal("email", lead.UtmMedium);
        Assert.Equal("spring-sale", lead.UtmCampaign);
        Assert.Equal("We use the information you send to respond to your request. Read our Privacy Policy.", lead.ConsentText);
        Assert.NotEqual(Guid.Empty, lead.SubmissionId);
        var extra = LeadForms.ParseExtra(lead.Extra);
        Assert.Equal(sample.ExtraKeys.OrderBy(k => k), extra.Keys.OrderBy(k => k));
        Assert.All(extra.Values, v => Assert.NotEqual("", v));
        if (sample.Values.TryGetValue("Message", out var message)) Assert.Equal(message, lead.Message);
        Assert.Empty(lead.Outbox);

        // The same rendered form posted again (double click, back and resubmit) adds nothing.
        var again = await session.PostFormAsync(form, sample.Path, sample.Values);
        Assert.Equal(HttpStatusCode.Redirect, again.StatusCode);
        Assert.Equal($"/thanks/{sample.Slug}", AdminSession.Location(again));
        Assert.Single(await factory.LeadsNamedAsync(name));
    }

    [Fact]
    public async Task Contact_with_interest_in_the_query_preselects_it_and_unknown_values_are_ignored()
    {
        var doc = await factory.GetDocAsync("/contact?interest=rentals");
        Assert.Equal("Rentals", doc.QuerySelectorAll("#Interest option").OfType<IHtmlOptionElement>().Single(o => o.IsSelected).Value);
        doc = await factory.GetDocAsync("/contact?interest=bogus");
        Assert.Equal("", doc.QuerySelectorAll("#Interest option").OfType<IHtmlOptionElement>().Single(o => o.IsSelected).Value);
    }

    [Fact]
    public async Task An_invalid_post_answers_200_with_a_linked_summary_inline_messages_kept_values_and_an_error_title()
    {
        var name = LeadSamples.Unique();
        var session = AdminSession.Anonymous(factory);
        var response = await factory.PostFormAsync(session, "/contact", "lead-contact",
            new() { ["Name"] = name, ["Email"] = "", ["Phone"] = "abc", ["Interest"] = "Sell", ["Message"] = "Kept message", ["PreferredContact"] = "Text" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = await AdminSession.ParseAsync(response);

        Assert.StartsWith("Error: ", doc.Title);
        var summary = doc.QuerySelector(".lead-form .error-summary")!;
        Assert.Equal("alert", summary.GetAttribute("role"));
        var links = summary.QuerySelectorAll("a").Select(a => a.GetAttribute("href")).ToList();
        Assert.Contains("/contact#Phone", links);
        foreach (var href in links)
        {
            var h = href!; var id = h[(h.IndexOf('#') + 1)..];
            Assert.NotNull(doc.GetElementById(id));
            Assert.Equal("true", doc.GetElementById(id)!.GetAttribute("aria-invalid"));
            Assert.NotNull(doc.GetElementById(id + "-error"));
            Assert.Contains(id + "-error", doc.GetElementById(id)!.GetAttribute("aria-describedby"));
        }
        Assert.StartsWith("Error:", doc.GetElementById("Phone-error")!.TextContent.Trim());

        // Everything typed is still in the form.
        Assert.Equal(name, doc.GetElementById("Name")!.GetAttribute("value"));
        Assert.Equal("abc", doc.GetElementById("Phone")!.GetAttribute("value"));
        Assert.Equal("Kept message", doc.GetElementById("Message")!.TextContent);
        Assert.Equal("Sell", doc.QuerySelectorAll("#Interest option").OfType<IHtmlOptionElement>().Single(o => o.IsSelected).Value);
        Assert.Equal("Text", doc.QuerySelectorAll("input[name=PreferredContact]").OfType<IHtmlInputElement>().Single(i => i.IsChecked).Value);
        Assert.Empty(await factory.LeadsNamedAsync(name));
    }

    [Fact]
    public async Task The_form_markup_has_labels_no_placeholders_no_required_attribute_and_a_hidden_honeypot()
    {
        var doc = await factory.GetDocAsync("/contact");
        var form = doc.QuerySelector("#lead-form form")!;
        Assert.Equal("/contact#lead-form", form.GetAttribute("action"));
        Assert.True(form.HasAttribute("novalidate"));
        Assert.Empty(form.QuerySelectorAll("[placeholder], [required], [style]"));
        foreach (var control in form.QuerySelectorAll("input:not([type=hidden]):not([type=radio]), select, textarea"))
        {
            Assert.NotNull(doc.QuerySelector($"label[for='{control.Id}']"));
        }
        Assert.Equal("email", doc.GetElementById("Email")!.GetAttribute("autocomplete"));
        Assert.Equal("tel", doc.GetElementById("Phone")!.GetAttribute("inputmode"));
        var honeypot = doc.QuerySelector(".hp")!;
        Assert.Equal("true", honeypot.GetAttribute("aria-hidden"));
        Assert.Equal("-1", honeypot.QuerySelector("input")!.GetAttribute("tabindex"));
        Assert.Contains("(required)", doc.QuerySelector("label[for=Name]")!.TextContent);
        Assert.NotNull(doc.GetElementById("lead-form-heading"));
        Assert.Contains("Fields marked (required)", doc.QuerySelector(".form-note")!.TextContent);
        Assert.Null(doc.GetElementById("Agent")); // nobody is public
    }

    [Fact]
    public async Task A_honeypot_post_is_stored_as_spam_looks_like_success_and_sends_nothing()
    {
        var name = LeadSamples.Unique();
        var sample = LeadSamples.For(LeadKind.Contact, name);
        sample.Values["reference_code"] = "I am a bot";
        var response = await factory.PostFormAsync(AdminSession.Anonymous(factory), sample.Path, sample.FormName, sample.Values);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/thanks/contact", AdminSession.Location(response));
        var lead = Assert.Single(await factory.LeadsNamedAsync(name));
        Assert.Equal(LeadStatus.Spam, lead.Status);
        Assert.Equal("honeypot", lead.SpamReason);
        Assert.Empty(lead.Outbox);
    }

    [Fact]
    public async Task A_post_within_three_seconds_is_spam_with_reason_fast()
    {
        var name = LeadSamples.Unique();
        var sample = LeadSamples.For(LeadKind.Showing, name);
        var response = await factory.PostFormAsync(AdminSession.Anonymous(factory), sample.Path, sample.FormName, sample.Values, seconds: 1);
        Assert.Equal("/thanks/showing", AdminSession.Location(response));
        var lead = Assert.Single(await factory.LeadsNamedAsync(name));
        Assert.Equal((LeadStatus.Spam, "fast"), (lead.Status, lead.SpamReason));
    }

    [Fact]
    public async Task A_post_without_a_readable_token_is_spam_with_reason_token()
    {
        var name = LeadSamples.Unique();
        var sample = LeadSamples.For(LeadKind.Contact, name);
        sample.Values["t"] = "tampered";
        var response = await factory.PostFormAsync(AdminSession.Anonymous(factory), sample.Path, sample.FormName, sample.Values);
        Assert.Equal("/thanks/contact", AdminSession.Location(response));
        Assert.Equal("token", Assert.Single(await factory.LeadsNamedAsync(name)).SpamReason);
    }

    [Fact]
    public async Task A_form_open_for_more_than_two_hours_asks_to_send_again_and_keeps_every_value()
    {
        var name = LeadSamples.Unique();
        var sample = LeadSamples.For(LeadKind.Contact, name);
        var response = await factory.PostFormAsync(AdminSession.Anonymous(factory), sample.Path, sample.FormName, sample.Values, seconds: 3 * 3600);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = await AdminSession.ParseAsync(response);
        Assert.Contains("open for a long time", doc.QuerySelector(".lead-form .error-summary")!.TextContent);
        Assert.Equal(name, doc.GetElementById("Name")!.GetAttribute("value"));
        Assert.Equal("Hello there", doc.GetElementById("Message")!.TextContent);
        Assert.Empty(await factory.LeadsNamedAsync(name));
    }

    [Theory]
    [InlineData("contact")]
    [InlineData("valuation")]
    [InlineData("showing")]
    [InlineData("relocation-guide")]
    public async Task Thank_you_pages_show_their_copy_and_are_noindex(string slug)
    {
        var response = await factory.CreateSiteClient().GetAsync("/thanks/" + slug);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = await AdminSession.ParseAsync(response);
        Assert.Equal("Request received", doc.QuerySelector("h1")!.TextContent.Trim());
        Assert.Contains(Spec.SeedBlocks()[$"thanks.{slug}.body"].Split('.')[0], doc.QuerySelector("main")!.TextContent);
        Assert.True(doc.QuerySelector("meta[name=robots]")?.GetAttribute("content")?.Contains("noindex") == true);
        Assert.StartsWith("Request received | ", doc.Title);
    }

    [Fact]
    public async Task An_unknown_thank_you_slug_is_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/thanks/newsletter")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateSiteClient().GetAsync("/thanks/agent")).StatusCode);
    }

    [Fact]
    public async Task A_post_without_the_antiforgery_token_is_400_with_the_friendly_page()
    {
        var response = await AdminSession.Anonymous(factory).PostBareAsync("/contact", new() { ["Name"] = "x", ["_handler"] = "lead-contact" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.Contains(Spec.SeedBlocks()["formerror.headline"], text);
        Assert.DoesNotContain(Spec.SeedBlocks()["notfound.headline"], text);
    }

    [Fact]
    public async Task Mail_off_stores_the_lead_creates_no_outbox_row_and_the_dashboard_says_so()
    {
        var name = LeadSamples.Unique();
        var sample = LeadSamples.For(LeadKind.Contact, name);
        await factory.UpdateSettingsAsync(s => s.LeadNotifyEmails = "owner@example.test");
        try
        {
            var response = await factory.PostFormAsync(AdminSession.Anonymous(factory), sample.Path, sample.FormName, sample.Values);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Empty(Assert.Single(await factory.LeadsNamedAsync(name)).Outbox);
            Assert.Equal(0, (await factory.DrainAsync()).Sent);

            var admin = await AdminSession.SignedInAsync(factory);
            var dashboard = await admin.GetDocAsync("/admin");
            Assert.Contains("Email is not set up on the server", dashboard.QuerySelector("#inquiries-heading")!.ParentElement!.TextContent);
            var list = await admin.GetDocAsync("/admin/leads");
            Assert.Contains(name, list.QuerySelector("main")!.TextContent);
        }
        finally
        {
            await factory.UpdateSettingsAsync(s => s.LeadNotifyEmails = "");
        }
    }
}

public class LeadAgentTests(LeadSiteFactory factory) : IClassFixture<LeadSiteFactory>
{
    [Fact]
    public async Task Agent_rules_across_get_post_and_thank_you()
    {
        await factory.MakeAgentPublicAsync("karly-rodrigue");
        try
        {
            var karly = Seeder.LoadAgents().Single(a => a.Slug == "karly-rodrigue").Name;

            // GET: a public slug preselects; an unknown or non-public slug is ignored.
            var doc = await factory.GetDocAsync("/contact?agent=karly-rodrigue");
            Assert.Equal("karly-rodrigue", doc.QuerySelectorAll("#Agent option").OfType<IHtmlOptionElement>().Single(o => o.IsSelected).Value);
            Assert.Equal(["", "karly-rodrigue"], doc.QuerySelectorAll("#Agent option").Select(o => o.GetAttribute("value")!));
            foreach (var slug in new[] { "nobody", "angela-fanguy" })
            {
                doc = await factory.GetDocAsync("/contact?agent=" + slug);
                Assert.Equal("", doc.QuerySelectorAll("#Agent option").OfType<IHtmlOptionElement>().Single(o => o.IsSelected).Value);
                Assert.DoesNotContain(slug, doc.QuerySelector("#lead-form")!.InnerHtml);
            }
            Assert.NotNull((await factory.GetDocAsync("/showing?agent=karly-rodrigue")).GetElementById("Agent"));
            Assert.Null((await factory.GetDocAsync("/home-valuation?agent=karly-rodrigue")).GetElementById("Agent"));

            // POST with a non-public slug is refused.
            var session = AdminSession.Anonymous(factory);
            var bad = LeadSamples.For(LeadKind.Contact, LeadSamples.Unique());
            bad.Values["Agent"] = "angela-fanguy";
            var refused = await factory.PostFormAsync(session, "/contact", "lead-contact", bad.Values);
            Assert.Equal(HttpStatusCode.OK, refused.StatusCode);
            Assert.Contains("Choose a team member from the list.", await refused.Content.ReadAsStringAsync());

            // POST with a public slug routes the lead and names her on the thank-you page.
            var name = LeadSamples.Unique();
            var good = LeadSamples.For(LeadKind.Contact, name);
            good.Values["Agent"] = "karly-rodrigue";
            var response = await factory.PostFormAsync(session, "/contact", "lead-contact", good.Values);
            Assert.Equal("/thanks/contact?agent=karly-rodrigue", AdminSession.Location(response));
            Assert.Equal("karly-rodrigue", Assert.Single(await factory.LeadsNamedAsync(name)).Agent!.Slug);

            var thanks = await factory.GetDocAsync("/thanks/contact?agent=karly-rodrigue");
            Assert.Contains($"Your inquiry has been received for {karly}.", thanks.QuerySelector("main")!.TextContent);
            thanks = await factory.GetDocAsync("/thanks/contact?agent=angela-fanguy");
            Assert.DoesNotContain("received for", thanks.QuerySelector("main")!.TextContent);
            thanks = await factory.GetDocAsync("/thanks/valuation?agent=karly-rodrigue");
            Assert.DoesNotContain("received for", thanks.QuerySelector("main")!.TextContent);
        }
        finally
        {
            await factory.ResetAgentsAsync();
        }
    }
}

public class LeadRateLimitTests(RateLimitedLeadSiteFactory factory) : IClassFixture<RateLimitedLeadSiteFactory>
{
    [Fact]
    public async Task The_fourth_post_in_the_window_is_429_across_form_paths_and_gets_are_never_limited()
    {
        var session = AdminSession.Anonymous(factory);
        foreach (var path in new[] { "/contact", "/showing", "/home-valuation" })
        {
            var response = await session.PostBareAsync(path, new() { ["Name"] = "x" });
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }
        var limited = await session.PostBareAsync("/relocation-guide", new() { ["Name"] = "x" });
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("600", limited.Headers.GetValues("Retry-After").Single());
        Assert.Contains("no-store", limited.Headers.CacheControl!.ToString());
        Assert.Equal("Too many requests. Please wait a few minutes and try again.", await limited.Content.ReadAsStringAsync());
        for (var i = 0; i < 6; i++) Assert.Equal(HttpStatusCode.OK, (await session.GetAsync("/contact")).StatusCode);
        // Other paths are not counted.
        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await session.PostBareAsync("/account/login", new() { ["x"] = "y" })).StatusCode);
    }
}

public class LeadMailFlowTests(MailOnLeadSiteFactory factory) : IClassFixture<MailOnLeadSiteFactory>
{
    private async Task<Lead> PostAsync(Action<Dictionary<string, string?>>? shape = null)
    {
        var name = LeadSamples.Unique();
        var sample = LeadSamples.For(LeadKind.Contact, name);
        shape?.Invoke(sample.Values);
        var response = await factory.PostFormAsync(AdminSession.Anonymous(factory), sample.Path, sample.FormName, sample.Values);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return Assert.Single(await factory.LeadsNamedAsync(name));
    }

    [Fact]
    public async Task Notify_and_agent_rows_are_queued_and_sent_and_ack_follows_the_switch()
    {
        factory.Sender.Sent.Clear();
        factory.Sender.Fail = false;
        await factory.MakeAgentPublicAsync("karly-rodrigue");
        try
        {
            await factory.UpdateAgentAsync("karly-rodrigue", a => a.Email = "karly@example.test");
            await factory.UpdateSettingsAsync(s => { s.LeadNotifyEmails = "owner@example.test"; s.SendAcknowledgements = false; });

            var lead = await PostAsync(v => v["Agent"] = "karly-rodrigue");
            Assert.Equal([OutboxPurpose.Notify, OutboxPurpose.Agent], lead.Outbox.Select(o => o.Purpose).OrderBy(p => p));
            Assert.Equal("owner@example.test", lead.Outbox.Single(o => o.Purpose == OutboxPurpose.Notify).To);

            var result = await factory.DrainAsync();
            Assert.Equal(2, result.Sent);
            Assert.Equal(["karly@example.test", "owner@example.test"], factory.Sender.Sent.SelectMany(m => m.To).Order());
            Assert.All(factory.Sender.Sent, m => Assert.Contains(lead.Name, m.Subject));
            Assert.Equal(0, (await factory.DrainAsync()).Sent); // nothing is sent twice

            // Acknowledgement on: the visitor gets the shared text only.
            await factory.UpdateSettingsAsync(s => s.SendAcknowledgements = true);
            factory.Sender.Sent.Clear();
            var second = await PostAsync();
            Assert.Contains(second.Outbox, o => o.Purpose == OutboxPurpose.Ack && o.To == "pat@example.test");
            await factory.DrainAsync();
            var ack = factory.Sender.Sent.Single(m => m.To.Contains("pat@example.test"));
            Assert.Equal("We received your request", ack.Subject);
            Assert.DoesNotContain("Hello there", ack.TextBody);
        }
        finally
        {
            await factory.ResetAgentsAsync();
            await factory.UpdateSettingsAsync(s => { s.LeadNotifyEmails = ""; s.SendAcknowledgements = false; });
        }
    }

    [Fact]
    public async Task A_failing_sender_keeps_one_lead_records_the_error_and_a_later_drain_sends_it()
    {
        factory.Sender.Sent.Clear();
        await factory.UpdateSettingsAsync(s => s.LeadNotifyEmails = "owner@example.test");
        try
        {
            factory.Sender.Fail = true;
            var lead = await PostAsync();
            var result = await factory.DrainAsync();
            Assert.Equal((0, 1), (result.Sent, result.Failed));
            var row = (await factory.LeadsNamedAsync(lead.Name)).Single().Outbox.Single();
            Assert.Equal(1, row.Attempts);
            Assert.Contains("InvalidOperationException", row.LastError);
            Assert.Null(row.SentUtc);
            Assert.True(row.NextAttemptUtc >= factory.Clock.GetUtcNow().UtcDateTime.AddMinutes(1) - TimeSpan.FromSeconds(1));

            Assert.Equal(0, (await factory.DrainAsync()).Failed); // not due yet: no retry storm
            factory.Sender.Fail = false;
            factory.Clock.Advance(TimeSpan.FromMinutes(2));
            Assert.Equal(1, (await factory.DrainAsync()).Sent);
            Assert.Single(factory.Sender.Sent, m => m.Subject.Contains(lead.Name));
            Assert.Single(await factory.LeadsNamedAsync(lead.Name));
        }
        finally
        {
            factory.Sender.Fail = false;
            await factory.UpdateSettingsAsync(s => s.LeadNotifyEmails = "");
        }
    }

    [Fact]
    public async Task After_eight_failures_the_row_gives_up()
    {
        await factory.UpdateSettingsAsync(s => s.LeadNotifyEmails = "owner@example.test");
        try
        {
            factory.Sender.Fail = true;
            var lead = await PostAsync();
            for (var i = 0; i < 8; i++)
            {
                await factory.DrainAsync();
                factory.Clock.Advance(TimeSpan.FromHours(25));
            }
            var row = (await factory.LeadsNamedAsync(lead.Name)).Single().Outbox.Single();
            Assert.Equal(8, row.Attempts);
            Assert.NotNull(row.FailedUtc);
            Assert.Equal(0, (await factory.DrainAsync()).Failed);
        }
        finally
        {
            factory.Sender.Fail = false;
            await factory.UpdateSettingsAsync(s => s.LeadNotifyEmails = "");
        }
    }

    [Fact]
    public async Task Admin_can_queue_a_notification_and_send_a_test_message()
    {
        await factory.UpdateSettingsAsync(s => s.LeadNotifyEmails = "owner@example.test");
        try
        {
            factory.Sender.Fail = false;
            var lead = await factory.AddLeadAsync(l => { l.Email = "pat@example.test"; l.Message = "Seeded message"; });
            var admin = await AdminSession.SignedInAsync(factory);

            var queued = await admin.SubmitAsync($"/admin/leads/{lead.Id}", "lead-notify", new());
            Assert.Equal(HttpStatusCode.Redirect, queued.StatusCode);
            Assert.Single(await factory.WithDbAsync(db => db.OutboxEmails.AsNoTracking().Where(o => o.LeadId == lead.Id).ToListAsync()));

            var mail = await admin.GetDocAsync("/admin/leads/mail");
            Assert.Contains("smtp.example.test:587", mail.QuerySelector("main")!.TextContent);
            Assert.Equal("owner@example.test", mail.GetElementById("To")!.GetAttribute("value"));
            var ok = await admin.SubmitAsync("/admin/leads/mail", "lead-mail-test", new() { ["To"] = "test@example.test" });
            Assert.Contains("Sent.", await ok.Content.ReadAsStringAsync());
            Assert.Contains(factory.Sender.Sent, m => m.Subject == "Test message from the Beautiful Day Realty website" && m.To.Contains("test@example.test"));

            factory.Sender.Fail = true;
            var failed = await admin.SubmitAsync("/admin/leads/mail", "lead-mail-test", new() { ["To"] = "test@example.test" });
            Assert.Contains("Not sent. InvalidOperationException", await failed.Content.ReadAsStringAsync());
        }
        finally
        {
            factory.Sender.Fail = false;
            await factory.UpdateSettingsAsync(s => s.LeadNotifyEmails = "");
        }
    }
}

public class LeadSaveFailureTests(FailingSaveLeadSiteFactory factory) : IClassFixture<FailingSaveLeadSiteFactory>
{
    [Fact]
    public async Task A_failed_save_shows_the_save_message_keeps_the_values_and_never_redirects()
    {
        var name = LeadSamples.Unique();
        var sample = LeadSamples.For(LeadKind.Contact, name);
        FailingSaveLeadSiteFactory.FailLeadSaves = true;
        try
        {
            var response = await factory.PostFormAsync(AdminSession.Anonymous(factory), sample.Path, sample.FormName, sample.Values);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Null(response.Headers.Location);
            var doc = await AdminSession.ParseAsync(response);
            Assert.Contains("We could not send your request", doc.QuerySelector(".lead-form .error-summary")!.TextContent);
            Assert.Equal(name, doc.GetElementById("Name")!.GetAttribute("value"));
            Assert.StartsWith("Error: ", doc.Title);
        }
        finally
        {
            FailingSaveLeadSiteFactory.FailLeadSaves = false;
        }
        Assert.Empty(await factory.LeadsNamedAsync(name));
    }
}

public class LeadAdminTests(MailOnLeadSiteFactory factory) : IClassFixture<MailOnLeadSiteFactory>
{
    [Fact]
    public async Task Export_requires_sign_in_has_the_bom_applies_the_filter_and_guards_formulas()
    {
        var anonymous = await AdminSession.Anonymous(factory).GetAsync("/admin/leads/export.csv");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
        Assert.StartsWith("/account/login", AdminSession.Location(anonymous));

        var tag = Guid.NewGuid().ToString("N")[..6];
        await factory.AddLeadAsync(l => { l.Name = $"=HYPERLINK(\"x\") {tag}"; l.Message = "line1\nline2, \"quoted\""; l.Extra = "{\"PropertyAddress\":\"9 Example Way\"}"; l.Kind = LeadKind.Valuation; });
        await factory.AddLeadAsync(l => { l.Name = $"Closed {tag}"; l.Status = LeadStatus.Closed; });

        var admin = await AdminSession.SignedInAsync(factory);
        var response = await admin.GetAsync("/admin/leads/export.csv?status=open");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv; charset=utf-8", response.Content.Headers.ContentType!.ToString());
        Assert.StartsWith("attachment", response.Content.Headers.ContentDisposition!.ToString());
        Assert.Contains("inquiries-", response.Content.Headers.ContentDisposition!.ToString());
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        var csv = Encoding.UTF8.GetString(bytes);
        Assert.StartsWith("﻿Id,Received (Central),Type,Status,Name,Email,Phone", csv);
        Assert.Contains($"'=HYPERLINK(\"\"x\"\") {tag}", csv);
        Assert.Contains("\"line1\nline2, \"\"quoted\"\"\"", csv);
        Assert.Contains("Property address: 9 Example Way", csv);
        Assert.DoesNotContain($"Closed {tag}", csv);

        var closed = Encoding.UTF8.GetString(await (await admin.GetAsync("/admin/leads/export.csv?status=Closed&kind=Contact")).Content.ReadAsByteArrayAsync());
        Assert.Contains($"Closed {tag}", closed);
        Assert.DoesNotContain("HYPERLINK", closed);
    }

    [Fact]
    public async Task List_filters_pages_and_links_to_detail()
    {
        var tag = Guid.NewGuid().ToString("N")[..6];
        for (var i = 0; i < 52; i++) await factory.AddLeadAsync(l => { l.Name = $"Bulk {tag} {i:00}"; l.Kind = LeadKind.Showing; });
        await factory.AddLeadAsync(l => { l.Name = $"Spammy {tag}"; l.Status = LeadStatus.Spam; l.SpamReason = "honeypot"; l.Kind = LeadKind.Showing; });
        var admin = await AdminSession.SignedInAsync(factory);

        var first = await admin.GetDocAsync("/admin/leads?status=open&kind=Showing");
        Assert.Equal(50, first.QuerySelectorAll("tbody tr").Length);
        Assert.Contains("Page 1 of", first.QuerySelector(".pager")!.TextContent);
        Assert.DoesNotContain($"Spammy {tag}", first.QuerySelector("main")!.TextContent);
        var next = first.QuerySelector(".pager a[href*='page=2']")!;
        var second = await admin.GetDocAsync(next.GetAttribute("href")!);
        Assert.NotEmpty(second.QuerySelectorAll("tbody tr"));
        Assert.NotNull(first.QuerySelector("caption"));

        var spam = await admin.GetDocAsync("/admin/leads?status=Spam");
        Assert.Contains($"Spammy {tag}", spam.QuerySelector("main")!.TextContent);
        var none = await admin.GetDocAsync("/admin/leads?status=Closed&kind=RelocationGuide");
        Assert.Contains("No inquiries match this filter.", none.QuerySelector("main")!.TextContent);
        Assert.Contains("/admin/leads/export.csv?status=Closed&amp;kind=RelocationGuide", none.QuerySelector("main")!.InnerHtml);
    }

    [Fact]
    public async Task Detail_shows_labeled_extra_fields_saves_status_and_notes_rescues_spam_and_deletes_with_the_outbox()
    {
        var lead = await factory.AddLeadAsync(l =>
        {
            l.Kind = LeadKind.Showing; l.Email = "pat@example.test"; l.Phone = "985 555 0100"; l.Message = "A\nB <b>bold</b>";
            l.Extra = JsonSerializer.Serialize(new Dictionary<string, string> { ["PropertyAddress"] = "5 Example Way", ["PreferredTime"] = "Saturday" });
            l.Status = LeadStatus.Spam; l.SpamReason = "fast";
            l.Outbox.Add(new OutboxEmail { Purpose = OutboxPurpose.Notify, To = "owner@example.test", NextAttemptUtc = DateTime.UtcNow.AddDays(5) });
        });
        var admin = await AdminSession.SignedInAsync(factory);
        var doc = await admin.GetDocAsync($"/admin/leads/{lead.Id}");
        var main = doc.QuerySelector("main")!;
        Assert.Contains("Property address or listing number", main.QuerySelector("dl")!.TextContent);
        Assert.Contains("5 Example Way", main.QuerySelector("dl")!.TextContent);
        Assert.Equal("mailto:pat@example.test", main.QuerySelector("dl a[href^='mailto:']")!.GetAttribute("href"));
        Assert.StartsWith("tel:", main.QuerySelector("dl a[href^='tel:']")!.GetAttribute("href"));
        Assert.Equal("A\nB <b>bold</b>", main.QuerySelector("p.preserve")!.TextContent); // encoded text, never markup
        Assert.Null(main.QuerySelector("p.preserve b"));
        Assert.Contains("Sent less than 3 seconds after the page loaded", main.TextContent);

        var rescued = await admin.SubmitAsync($"/admin/leads/{lead.Id}", "lead-notspam", new());
        Assert.Equal(HttpStatusCode.Redirect, rescued.StatusCode);
        Assert.Equal(LeadStatus.New, (await factory.WithDbAsync(db => db.Leads.AsNoTracking().SingleAsync(l => l.Id == lead.Id))).Status);

        var saved = await admin.SubmitAsync($"/admin/leads/{lead.Id}", "lead-status", new() { ["Status"] = "Contacted", ["Notes"] = "Called back." });
        Assert.Equal($"/admin/leads/{lead.Id}?saved=1", AdminSession.Location(saved));
        var row = await factory.WithDbAsync(db => db.Leads.AsNoTracking().SingleAsync(l => l.Id == lead.Id));
        Assert.Equal((LeadStatus.Contacted, "Called back."), (row.Status, row.Notes));

        var confirm = await admin.GetDocAsync($"/admin/leads/{lead.Id}/delete");
        Assert.Contains("permanently", confirm.QuerySelector("main")!.TextContent);
        var deleted = await admin.SubmitAsync($"/admin/leads/{lead.Id}/delete", "lead-delete", new());
        Assert.Equal("/admin/leads?saved=1", AdminSession.Location(deleted));
        Assert.Equal(0, await factory.WithDbAsync(db => db.Leads.CountAsync(l => l.Id == lead.Id)));
        Assert.Equal(0, await factory.WithDbAsync(db => db.OutboxEmails.CountAsync(o => o.LeadId == lead.Id)));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/admin/leads/{lead.Id}")).StatusCode);
    }

    [Fact]
    public async Task Settings_has_the_acknowledgement_switch_and_the_nav_links_to_inquiries()
    {
        var admin = await AdminSession.SignedInAsync(factory);
        var settings = await admin.GetDocAsync("/admin/settings");
        Assert.NotNull(settings.QuerySelector("input#SendAcknowledgements"));
        Assert.Equal("Inquiries", settings.QuerySelectorAll(".admin-nav a").Skip(1).First().TextContent.Trim());
        var response = await admin.SubmitAsync("/admin/settings", "settings", new() { ["SendAcknowledgements"] = "on" });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True((await factory.WithDbAsync(db => db.SiteSettings.AsNoTracking().SingleAsync())).SendAcknowledgements);
        await factory.UpdateSettingsAsync(s => s.SendAcknowledgements = false);
    }
}

public class LeadSchemaGateTests(GatedSiteFactory factory) : IClassFixture<GatedSiteFactory>
{
    private const string AdminOrigin = "https://admin.beautifuldayrealty.com";
    private const string Www = "https://www.beautifuldayrealty.com";

    [Fact]
    public async Task The_app_starts_without_AddLeads_pages_have_no_form_admin_says_so_and_the_forms_switch_on_after_the_import()
    {
        // Pages render as before S6: intro plus contact panel, no form.
        foreach (var path in new[] { "/contact", "/home-valuation", "/showing", "/relocation-guide" })
        {
            var response = await factory.GetAsync(Www + path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var doc = await response.DocAsync();
            Assert.Null(doc.QuerySelector("main form"));
            Assert.Null(doc.QuerySelector(".lead-form"));
            Assert.NotNull(doc.QuerySelector(".contact-panel"));
        }

        var diag = await factory.GetAsync(Www + "/internal/diag", headers: (SiteEndpoints.InternalTokenHeader, ProductionSiteFactory.Token));
        Assert.Contains("lead capture: off (AddLeads pending)", await diag.BodyAsync());

        var outbox = await factory.SendAsync(Www + "/internal/run/outbox", HttpMethod.Post, null, (SiteEndpoints.InternalTokenHeader, ProductionSiteFactory.Token));
        Assert.Equal("lead capture is off", await outbox.BodyAsync());

        var admin = new AdminSession(AdminSession.NewClient(factory, AdminOrigin));
        await admin.SubmitAsync("/account/login", "login", new() { ["Email"] = SiteFactory.AdminEmail, ["Password"] = SiteFactory.AdminPassword });
        const string notice = "Inquiry forms are switched off until the database update is imported";
        Assert.Contains(notice, (await admin.GetDocAsync("/admin/leads")).QuerySelector("main")!.TextContent);
        Assert.Contains(notice, (await admin.GetDocAsync("/admin")).QuerySelector("#inquiries-heading")!.ParentElement!.TextContent);
        Assert.Contains(notice, (await admin.GetDocAsync("/admin/leads/mail")).QuerySelector("main")!.TextContent);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await admin.GetAsync("/admin/leads/export.csv")).StatusCode);

        // The owner imports schema.sql; the forms appear on their own within 30 seconds.
        using (var db = factory.Database.Open()) await db.Database.MigrateAsync();
        factory.Clock.Advance(TimeSpan.FromSeconds(31));
        var after = await (await factory.GetAsync(Www + "/contact")).DocAsync();
        Assert.NotNull(after.QuerySelector("#lead-form form"));
        Assert.Contains("lead capture: on", await (await factory.GetAsync(Www + "/internal/diag", headers: (SiteEndpoints.InternalTokenHeader, ProductionSiteFactory.Token))).BodyAsync());
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/admin/leads")).StatusCode);
    }
}

public class LeadProductionStartTests
{
    [Fact]
    public async Task With_no_Email_settings_production_passes_the_startup_checks_and_serves_the_form()
    {
        using var factory = new ProductionSiteFactory();
        var response = await factory.GetAsync("https://www.beautifuldayrealty.com/contact");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var doc = await response.DocAsync();
        Assert.NotNull(doc.QuerySelector("#lead-form form"));
        Assert.False(factory.Services.GetRequiredService<MailSettings>().IsConfigured);
        // A post without the antiforgery token is a friendly 400, not a crash.
        var post = await factory.SendAsync("https://www.beautifuldayrealty.com/contact", HttpMethod.Post);
        Assert.Equal(HttpStatusCode.BadRequest, post.StatusCode);
    }
}
