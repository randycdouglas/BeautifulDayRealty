using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Tests;

/// <summary>Shared helpers: the contract fixture, a fake token and the post.</summary>
public static class IntakeSamples
{
    /// <summary>A fake 40-character token that exists only in the test process.</summary>
    public static readonly string Token = new('k', 40);

    public const string Path = "/internal/leads/listing";
    public const string SearchOrigin = "https://search.beautifuldayrealty.com";

    public static string FixtureText() => File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", "lead-intake-v1.json"));

    /// <summary>The fixture with a fresh submission id (and any changes <paramref name="shape"/> makes).</summary>
    public static JsonObject Payload(Action<JsonObject>? shape = null)
    {
        var node = JsonNode.Parse(FixtureText())!.AsObject();
        node["submissionId"] = Guid.NewGuid().ToString();
        node["name"] = "Jane " + Guid.NewGuid().ToString("N")[..8];
        shape?.Invoke(node);
        return node;
    }

    public static Task<HttpResponseMessage> PostAsync(HttpClient client, string body, string? token = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Path) { Content = new StringContent(body, Encoding.UTF8, new MediaTypeHeaderValue("application/json")) };
        if (token is not null) request.Headers.Add(SiteEndpoints.InternalTokenHeader, token);
        return client.SendAsync(request);
    }

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
}

/// <summary>Mail configured, intake token set.</summary>
public class IntakeSiteFactory : MailOnLeadSiteFactory
{
    protected override Dictionary<string, string> Extra =>
        new(base.Extra) { [LeadIntake.TokenKey] = IntakeSamples.Token };
}

/// <summary>A configured token that is too short to count.</summary>
public sealed class ShortTokenSiteFactory : MailOnLeadSiteFactory
{
    protected override Dictionary<string, string> Extra =>
        new(base.Extra) { [LeadIntake.TokenKey] = "too-short-token" };
}

/// <summary>Production host with the leads migration still pending and a valid intake token.</summary>
public sealed class GatedIntakeSiteFactory : ProductionSiteFactory
{
    public GatedIntakeSiteFactory() : base(f =>
    {
        f.Settings["Admin:Email"] = SiteFactory.AdminEmail;
        f.Settings["Admin:Password"] = SiteFactory.AdminPassword;
        f.Settings["LeadCapture:Worker:Enabled"] = "false";
        f.Settings[LeadIntake.TokenKey] = IntakeSamples.Token;
    }, true, GatedSiteFactory.BeforeLeads)
    {
    }
}

public class LeadIntakeTests(IntakeSiteFactory factory) : IClassFixture<IntakeSiteFactory>
{
    private HttpClient Client() => AdminSession.NewClient(factory, "https://localhost");

    private async Task<Lead> StoredAsync(string name) => Assert.Single(await factory.LeadsNamedAsync(name));

    private async Task<T> WithSearchAsync<T>(Func<Task<T>> work)
    {
        await factory.UpdateSettingsAsync(s => { s.SearchBaseUrl = IntakeSamples.SearchOrigin; s.LeadNotifyEmails = "owner@example.test"; s.SendAcknowledgements = true; });
        try
        {
            factory.Sender.Sent.Clear();
            return await work();
        }
        finally
        {
            await factory.UpdateSettingsAsync(s => { s.SearchBaseUrl = ""; s.LeadNotifyEmails = ""; s.SendAcknowledgements = false; });
        }
    }

    [Fact]
    public void The_fixture_is_the_contract_sample()
    {
        var node = JsonNode.Parse(IntakeSamples.FixtureText())!.AsObject();
        Assert.Equal(1, (int)node["version"]!);
        Assert.Equal("0f8fad5b-d9cb-469f-a165-70867728950e", (string)node["submissionId"]!);
        Assert.Equal("question", (string)node["request"]!);
        Assert.Equal("2024001", (string)node["listing"]!["mlsNumber"]!);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("wrong-token-wrong-token-wrong-token-1234")]
    public async Task No_or_wrong_token_is_404_and_nothing_is_stored(string? token)
    {
        var payload = IntakeSamples.Payload();
        var response = await IntakeSamples.PostAsync(Client(), payload.ToJsonString(), token);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await factory.LeadsNamedAsync((string)payload["name"]!));
    }

    [Fact]
    public async Task A_configured_token_under_32_characters_and_no_token_at_all_are_404()
    {
        using var shortFactory = new ShortTokenSiteFactory();
        var payload = IntakeSamples.Payload();
        var a = await IntakeSamples.PostAsync(AdminSession.NewClient(shortFactory, "https://localhost"), payload.ToJsonString(), "too-short-token");
        Assert.Equal(HttpStatusCode.NotFound, a.StatusCode);
        Assert.Empty(await shortFactory.LeadsNamedAsync((string)payload["name"]!));

        using var none = new MailOnLeadSiteFactory();
        var b = await IntakeSamples.PostAsync(AdminSession.NewClient(none, "https://localhost"), payload.ToJsonString(), IntakeSamples.Token);
        Assert.Equal(HttpStatusCode.NotFound, b.StatusCode);
    }

    [Fact]
    public async Task The_fixture_is_stored_as_a_listing_inquiry_mailed_to_the_office_with_the_visitor_as_reply_to()
    {
        await WithSearchAsync(async () =>
        {
            var payload = IntakeSamples.Payload();
            var name = (string)payload["name"]!;
            var response = await IntakeSamples.PostAsync(Client(), payload.ToJsonString(), IntakeSamples.Token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
            var json = await IntakeSamples.JsonAsync(response);
            Assert.False(json.GetProperty("duplicate").GetBoolean());

            var lead = await StoredAsync(name);
            Assert.Equal(json.GetProperty("id").GetInt32(), lead.Id);
            Assert.Equal(LeadKind.Listing, lead.Kind);
            Assert.Equal(LeadStatus.New, lead.Status);
            Assert.Null(lead.AgentId);
            Assert.Equal("search: /listing/2024001", lead.SourcePath);
            Assert.Equal(LeadInterest.Buy, lead.Interest);
            Assert.Equal("jane@example.com", lead.Email);
            Assert.Equal("985 555 0100", lead.Phone);
            Assert.Equal("Is the roof new?", lead.Message);
            Assert.Equal((string)payload["consentText"]!, lead.ConsentText);
            Assert.Equal("search.beautifuldayrealty.com", lead.ReferrerHost);
            var extra = LeadForms.ParseExtra(lead.Extra);
            Assert.Equal("Question about the property", extra["Request"]);
            Assert.Equal("106 Oak St, Houma, LA 70360", extra["ListingAddress"]);
            Assert.Equal("2024001", extra["ListingNumber"]);
            Assert.Equal("$106,000", extra["ListingPrice"]);
            Assert.Equal("Active", extra["ListingStatus"]);
            Assert.Equal("https://search.beautifuldayrealty.com/listing/2024001", extra["ListingUrl"]);
            Assert.False(extra.ContainsKey("PreferredTime"));
            Assert.Equal([OutboxPurpose.Notify, OutboxPurpose.Ack], lead.Outbox.Select(o => o.Purpose).Order());

            await factory.DrainAsync();
            var notify = factory.Sender.Sent.Single(m => m.To.Contains("owner@example.test") && m.Subject.Contains(name));
            Assert.Equal("jane@example.com", notify.ReplyTo);
            Assert.Equal($"New listing inquiry from {name}: 106 Oak St, Houma, LA 70360", notify.Subject);
            Assert.Contains("Property address: 106 Oak St, Houma, LA 70360", notify.TextBody);
            Assert.Contains("MLS number: 2024001", notify.TextBody);
            Assert.Contains("Request: Question about the property", notify.TextBody);
            Assert.Contains("Listing page: https://search.beautifuldayrealty.com/listing/2024001", notify.TextBody);
            Assert.Contains("Is the roof new?", notify.TextBody);
            Assert.Contains(factory.Sender.Sent, m => m.To.Contains("jane@example.com"));
            return 0;
        });
    }

    [Fact]
    public async Task A_withheld_address_uses_the_mls_number_in_the_subject_and_a_rental_has_no_buy_interest()
    {
        await WithSearchAsync(async () =>
        {
            var payload = IntakeSamples.Payload(p =>
            {
                p["request"] = "showing";
                p["preferredTime"] = "Saturday morning";
                p["message"] = "";
                p["listing"]!["address"] = "";
                p["listing"]!["rental"] = true;
            });
            var response = await IntakeSamples.PostAsync(Client(), payload.ToJsonString(), IntakeSamples.Token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var lead = await StoredAsync((string)payload["name"]!);
            Assert.Equal(LeadInterest.None, lead.Interest);
            Assert.Equal("Showing request", LeadForms.ParseExtra(lead.Extra)["Request"]);
            Assert.Equal("Saturday morning", LeadForms.ParseExtra(lead.Extra)["PreferredTime"]);
            await factory.DrainAsync();
            Assert.EndsWith(": MLS 2024001", factory.Sender.Sent.First(m => m.To.Contains("owner@example.test") && m.Subject.Contains((string)payload["name"]!)).Subject);
            return 0;
        });
    }

    [Fact]
    public async Task The_same_submission_id_twice_stores_one_inquiry()
    {
        var payload = IntakeSamples.Payload();
        var first = await IntakeSamples.PostAsync(Client(), payload.ToJsonString(), IntakeSamples.Token);
        var second = await IntakeSamples.PostAsync(Client(), payload.ToJsonString(), IntakeSamples.Token);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var a = await IntakeSamples.JsonAsync(first);
        var b = await IntakeSamples.JsonAsync(second);
        Assert.False(a.GetProperty("duplicate").GetBoolean());
        Assert.True(b.GetProperty("duplicate").GetBoolean());
        Assert.Equal(a.GetProperty("id").GetInt32(), b.GetProperty("id").GetInt32());
        Assert.Single(await factory.LeadsNamedAsync((string)payload["name"]!));
    }

    [Theory]
    [InlineData("honeypot")]
    [InlineData("fast")]
    [InlineData("token")]
    public async Task A_spam_verdict_is_stored_as_spam_without_mail_and_the_owner_can_rescue_it(string reason)
    {
        await WithSearchAsync(async () =>
        {
            var payload = IntakeSamples.Payload(p => p["spamReason"] = reason);
            var response = await IntakeSamples.PostAsync(Client(), payload.ToJsonString(), IntakeSamples.Token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var lead = await StoredAsync((string)payload["name"]!);
            Assert.Equal(LeadStatus.Spam, lead.Status);
            Assert.Equal(reason, lead.SpamReason);
            Assert.Empty(lead.Outbox);
            await factory.DrainAsync();
            Assert.Empty(factory.Sender.Sent);

            var admin = await AdminSession.SignedInAsync(factory);
            var rescued = await admin.SubmitAsync($"/admin/leads/{lead.Id}", "lead-notspam", new());
            Assert.Equal(HttpStatusCode.Redirect, rescued.StatusCode);
            var queued = await admin.SubmitAsync($"/admin/leads/{lead.Id}", "lead-notify", new());
            Assert.Equal(HttpStatusCode.Redirect, queued.StatusCode);
            await factory.DrainAsync();
            Assert.Contains(factory.Sender.Sent, m => m.To.Contains("owner@example.test"));
            return 0;
        });
    }

    public static TheoryData<string, Action<JsonObject>> Refused() => new()
    {
        { "missing name", p => p["name"] = "" },
        { "no email and no phone", p => { p["email"] = ""; p["phone"] = ""; } },
        { "bad email", p => p["email"] = "not-an-email" },
        { "bad version", p => p["version"] = 2 },
        { "no version", p => p.Remove("version") },
        { "bad submission id", p => p["submissionId"] = "not-a-guid" },
        { "request other", p => p["request"] = "other" },
        { "request missing", p => p.Remove("request") },
        { "too large", p => p["message"] = new string('x', 17000) },
    };

    [Theory, MemberData(nameof(Refused))]
    public async Task A_refused_payload_is_400_with_an_error_and_nothing_is_stored(string label, Action<JsonObject> shape)
    {
        _ = label;
        var payload = IntakeSamples.Payload();
        var name = (string)payload["name"]!;
        shape(payload);
        var before = await factory.WithDbAsync(db => db.Leads.CountAsync());
        var response = await IntakeSamples.PostAsync(Client(), payload.ToJsonString(), IntakeSamples.Token);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace((await IntakeSamples.JsonAsync(response)).GetProperty("error").GetString()));
        Assert.Equal(before, await factory.WithDbAsync(db => db.Leads.CountAsync()));
        Assert.Empty(await factory.LeadsNamedAsync(name));
    }

    [Theory]
    [InlineData("[1,2]")]
    [InlineData("not json")]
    [InlineData("")]
    public async Task A_body_that_is_not_a_json_object_is_400(string body)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await IntakeSamples.PostAsync(Client(), body, IntakeSamples.Token)).StatusCode);
    }

    [Theory]
    [InlineData("https://evil.example.com/listing/2024001", false)]
    [InlineData("http://search.beautifuldayrealty.com/listing/2024001", false)]
    [InlineData("https://user:pw@search.beautifuldayrealty.com/listing/2024001", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("https://search.beautifuldayrealty.com/listing/2024001", true)]
    public async Task The_listing_link_is_kept_only_on_the_search_host_and_rendered_as_a_link_only_then(string url, bool kept)
    {
        await WithSearchAsync(async () =>
        {
            var payload = IntakeSamples.Payload(p => p["listing"]!["url"] = url);
            Assert.Equal(HttpStatusCode.OK, (await IntakeSamples.PostAsync(Client(), payload.ToJsonString(), IntakeSamples.Token)).StatusCode);
            var lead = await StoredAsync((string)payload["name"]!);
            var stored = LeadForms.ParseExtra(lead.Extra).GetValueOrDefault("ListingUrl", "");
            Assert.Equal(kept ? url : "", stored);

            var admin = await AdminSession.SignedInAsync(factory);
            var doc = await admin.GetDocAsync($"/admin/leads/{lead.Id}");
            var link = doc.QuerySelector("main dl a[href^='https://search.']");
            if (kept) Assert.Equal(url, link!.GetAttribute("href"));
            else Assert.Null(link);
            return 0;
        });
    }

    [Fact]
    public async Task Admin_filters_by_Listing_inquiry_the_csv_has_the_details_and_there_is_no_thank_you_page()
    {
        var payload = IntakeSamples.Payload();
        var name = (string)payload["name"]!;
        await IntakeSamples.PostAsync(Client(), payload.ToJsonString(), IntakeSamples.Token);
        var admin = await AdminSession.SignedInAsync(factory);

        var index = await admin.GetDocAsync("/admin/leads?status=open&kind=Listing");
        Assert.Contains(name, index.QuerySelector("main")!.TextContent);
        Assert.Contains(index.QuerySelectorAll("option"), o => o.TextContent.Trim() == "Listing inquiry");
        var other = await admin.GetDocAsync("/admin/leads?status=open&kind=Contact");
        Assert.DoesNotContain(name, other.QuerySelector("main")!.TextContent);

        var csv = Encoding.UTF8.GetString(await (await admin.GetAsync("/admin/leads/export.csv?status=open&kind=Listing")).Content.ReadAsByteArrayAsync());
        Assert.Contains(name, csv);
        Assert.Contains("Property address: 106 Oak St, Houma, LA 70360", csv);
        Assert.Contains("Listing inquiry", csv);

        Assert.Equal(HttpStatusCode.NotFound, (await Client().GetAsync("/thanks/listing")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client().GetAsync("/listing")).StatusCode);
    }

    [Fact]
    public void Only_a_token_of_32_characters_or_more_counts_as_configured()
    {
        Assert.True(LeadIntake.IsConfigured(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [LeadIntake.TokenKey] = IntakeSamples.Token }).Build()));
        Assert.False(LeadIntake.IsConfigured(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [LeadIntake.TokenKey] = "short" }).Build()));
    }
}

public class LeadIntakeGateTests(GatedIntakeSiteFactory factory) : IClassFixture<GatedIntakeSiteFactory>
{
    [Fact]
    public async Task Before_the_leads_migration_the_intake_is_503_so_the_sender_retries()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "https://www.beautifuldayrealty.com" + IntakeSamples.Path)
        {
            Content = new StringContent(IntakeSamples.Payload().ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Add(SiteEndpoints.InternalTokenHeader, IntakeSamples.Token);
        var response = await factory.Client().SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var diag = await factory.GetAsync("https://www.beautifuldayrealty.com/internal/diag", headers: (SiteEndpoints.InternalTokenHeader, ProductionSiteFactory.Token));
        Assert.Contains("lead intake: configured", await diag.Content.ReadAsStringAsync());
    }
}

public class LeadIntakeGuardTests
{
    [Fact]
    public void No_tracked_settings_file_holds_an_intake_token()
    {
        var files = Directory.EnumerateFiles(RepoRoot.Combine("src"), "appsettings*.json", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .ToList();
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (doc.RootElement.TryGetProperty("Leads", out var leads) && leads.ValueKind == JsonValueKind.Object && leads.TryGetProperty("IntakeToken", out var token))
            {
                Assert.True(string.IsNullOrEmpty(token.GetString()), $"{Path.GetFileName(file)} holds Leads:IntakeToken.");
            }
        }
    }

    [Fact]
    public void Public_forms_exclude_the_intake_only_listing_form()
    {
        Assert.DoesNotContain(LeadForms.PublicSpecs, s => s.Kind == LeadKind.Listing);
        Assert.Contains(LeadForms.Specs, s => s.Kind == LeadKind.Listing);
        Assert.Null(LeadForms.ForSlug("listing"));
        Assert.Equal("Listing inquiry", LeadForms.KindLabel(LeadKind.Listing));
    }
}
