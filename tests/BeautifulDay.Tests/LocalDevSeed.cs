using AngleSharp.Html.Dom;
using System.Net;

namespace BeautifulDay.Tests;

/// <summary>[Fact] that runs only when BDR_LOCAL_SEED_URL is set (a running local development site).</summary>
public sealed class LocalDevFactAttribute : FactAttribute
{
    public LocalDevFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BDR_LOCAL_SEED_URL"))) Skip = "Set BDR_LOCAL_SEED_URL (and BDR_ADMIN_EMAIL, BDR_ADMIN_PASSWORD) to load the owner's portraits into a local development site.";
    }
}

/// <summary>
/// Local screenshots only: uploads the owner-supplied photographs from <c>.local/portraits/</c> (never committed) through the site's own admin media and
/// team forms, chooses the card portraits, gives Karly the fishing photograph for the home story frame, and approves the three agents.
/// Never run against production: it refuses any host other than localhost.
/// </summary>
public class LocalDevSeed
{
    private sealed record Upload(string File, string Alt, int FocusX, int FocusY);

    [LocalDevFact]
    public async Task Load_the_owners_portraits_into_the_local_site_and_approve_the_agents()
    {
        var baseUrl = Environment.GetEnvironmentVariable("BDR_LOCAL_SEED_URL")!.TrimEnd('/');
        Assert.Equal("localhost", new Uri(baseUrl).Host);
        var handler = new HttpClientHandler { UseCookies = true, AllowAutoRedirect = false, ServerCertificateCustomValidationCallback = (_, _, _, _) => true };
        var session = new AdminSession(new HttpClient(handler) { BaseAddress = new Uri(baseUrl) });

        var login = await session.SubmitAsync("/account/login", "login", new() { ["Email"] = Environment.GetEnvironmentVariable("BDR_ADMIN_EMAIL"), ["Password"] = Environment.GetEnvironmentVariable("BDR_ADMIN_PASSWORD") });
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);

        var dir = RepoRoot.Combine(".local", "portraits");
        var uploads = new[]
        {
            new Upload("karly-rodrigue-headshot.jpg", "Portrait of Karly Rodrigue, broker and owner", 50, 25),
            new Upload("karly-rodrigue-fishing-1.png", "Karly Rodrigue smiling on a boat on the bayou, holding up two redfish", 50, 25),
            new Upload("angela-fanguy-headshot.jpg", "Portrait of Angela Fanguy, real estate agent", 50, 25),
            new Upload("sarah-smith-1.jpg", "Portrait of Sarah Smith, real estate agent", 50, 25),
        };
        var index = await session.GetDocAsync("/admin/media");
        foreach (var u in uploads)
        {
            if (index.QuerySelector("main")!.TextContent.Contains(u.Alt)) continue;
            var values = new Dictionary<string, string?> { ["Alt"] = u.Alt, ["Source"] = "OwnerSupplied", ["IsDecorative"] = null };
            var response = await session.SubmitAsync("/admin/media", "media-upload", values, ("File", u.File, await File.ReadAllBytesAsync(Path.Combine(dir, u.File))));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            index = await session.GetDocAsync("/admin/media");
        }

        var team = await session.GetDocAsync("/admin/team");
        int AgentId(string name) => int.Parse(team.QuerySelectorAll("main a").First(a => a.TextContent.Contains(name)).GetAttribute("href")!.Split('/').Last());

        foreach (var (name, card, profile) in new[]
        {
            ("Karly Rodrigue", "Portrait of Karly Rodrigue", "Karly Rodrigue smiling on a boat"),
            ("Angela Fanguy", "Portrait of Angela Fanguy", ""),
            ("Sarah Smith", "Portrait of Sarah Smith", ""),
        })
        {
            var id = AgentId(name);
            var path = $"/admin/team/{id}";
            var doc = await session.GetDocAsync(path);
            string? OptionFor(string select, string text) =>
                text.Length == 0 ? "" : doc.QuerySelectorAll($"select[name={select}] option").OfType<IHtmlOptionElement>().First(o => o.Text.Contains(text)).Value;
            var values = new Dictionary<string, string?> { ["PhotoMediaId"] = OptionFor("PhotoMediaId", card), ["ProfilePhotoMediaId"] = OptionFor("ProfilePhotoMediaId", profile) };
            var saved = await session.SubmitAsync(path, "team-edit", values);
            Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
            var approve = await session.GetDocAsync($"/admin/team/{id}/approve");
            if (approve.QuerySelector("form") is not null)
            {
                Assert.Equal(HttpStatusCode.Redirect, (await session.SubmitAsync($"/admin/team/{id}/approve", "team-approve", [])).StatusCode);
            }
        }
    }
}
