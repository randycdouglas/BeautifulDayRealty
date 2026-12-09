using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BeautifulDay.Tests;

public class SettingsTests(SiteFactory factory) : IClassFixture<SiteFactory>
{
    private Task BlankAsync(Action<Web.Data.SiteSettings>? more = null) => factory.UpdateSettingsAsync(s =>
    {
        s.Street = "210 Edith St"; s.Phone = ""; s.PhoneVerified = false; s.Email = ""; s.HoursText = ""; s.LicenseText = "";
        more?.Invoke(s);
    });

    [Fact]
    public async Task Footer_shows_legal_name_and_address_through_NapBlock()
    {
        await BlankAsync();
        var doc = await factory.GetDocAsync("/");
        var nap = doc.QuerySelector("footer address.nap");
        Assert.NotNull(nap);
        Assert.Contains("Beautiful Day Realty, LLC", nap!.TextContent);
        Assert.Contains("210 Edith St", nap.TextContent);
        Assert.Contains("Houma, LA 70360", nap.TextContent);
        Assert.Contains("Equal Housing Opportunity", doc.QuerySelector("footer")!.TextContent);
    }

    [Fact]
    public async Task Blank_phone_email_hours_and_licence_render_no_markup()
    {
        await BlankAsync();
        var doc = await factory.GetDocAsync("/");
        Assert.Empty(doc.QuerySelectorAll("a[href^='tel:']"));
        Assert.Empty(doc.QuerySelectorAll("a[href^='mailto:']"));
        Assert.Empty(doc.QuerySelectorAll(".nap__hours"));
        Assert.DoesNotContain(doc.QuerySelectorAll(".site-footer__legal p"), p => p.TextContent.Contains("Licen", StringComparison.OrdinalIgnoreCase));
        Assert.Single(doc.QuerySelectorAll(".site-footer__legal p")); // only the Equal Housing line
    }

    [Fact]
    public async Task Unverified_phone_renders_nothing_and_verified_phone_is_a_tel_link()
    {
        await BlankAsync(s => { s.Phone = "(985) 555-0100"; s.PhoneVerified = false; });
        var doc = await factory.GetDocAsync("/");
        Assert.Empty(doc.QuerySelectorAll("a[href^='tel:']"));
        Assert.DoesNotContain("555", doc.Body!.TextContent);

        await BlankAsync(s => { s.Phone = "(985) 555-0100"; s.PhoneVerified = true; });
        doc = await factory.GetDocAsync("/");
        var tel = Assert.Single(doc.QuerySelectorAll("footer a[href^='tel:']"));
        Assert.Equal("tel:9855550100", tel.GetAttribute("href"));
        Assert.Equal("(985) 555-0100", tel.TextContent.Trim());
    }

    [Fact]
    public async Task Filled_email_hours_and_licence_render()
    {
        await BlankAsync(s => { s.Email = "hello@example.test"; s.HoursText = "Mon-Fri 9-5"; s.LicenseText = "License line"; });
        var doc = await factory.GetDocAsync("/");
        Assert.Equal("mailto:hello@example.test", doc.QuerySelector("footer a[href^='mailto:']")!.GetAttribute("href"));
        Assert.Equal("Mon-Fri 9-5", doc.QuerySelector(".nap__hours")!.TextContent.Trim());
        Assert.Contains("License line", doc.QuerySelector(".site-footer__legal")!.TextContent);
    }

    [Fact]
    public async Task Changing_a_setting_or_block_changes_the_page_after_invalidation()
    {
        await BlankAsync();
        await factory.UpdateSettingsAsync(s => s.Street = "1 Changed Way");
        Assert.Contains("1 Changed Way", (await factory.GetDocAsync("/")).QuerySelector("footer address")!.TextContent);

        await factory.UpdateBlockAsync("home.1.headline", "A different headline.");
        Assert.Equal("A different headline.", (await factory.GetDocAsync("/")).QuerySelector("h1")!.TextContent.Trim());
        await factory.UpdateBlockAsync("home.1.headline", "Every beautiful day begins with home.");
    }

    [Fact]
    public async Task Blank_block_hides_its_element()
    {
        await factory.UpdateBlockAsync("home.9.body", "");
        var doc = await factory.GetDocAsync("/");
        Assert.Empty(doc.QuerySelectorAll(".closing-band p"));
        await factory.UpdateBlockAsync("home.9.body", "You don’t have to have everything figured out. Start with a conversation.");
    }

    [Fact]
    public async Task Seed_has_twenty_four_pages_and_search_url_blank_in_development()
    {
        var db = await factory.Services.GetRequiredService<IDbContextFactory<Web.Data.SiteDbContext>>().CreateDbContextAsync();
        await using (db)
        {
            Assert.Equal(24, await db.SitePages.CountAsync()); // 14 site pages, 4 communities (S5) and 6 guides (S7)
            var s = await db.SiteSettings.SingleAsync();
            Assert.Equal("", s.SearchBaseUrl);
            Assert.Equal("", s.Phone);
            Assert.False(s.PhoneVerified);
            Assert.False(s.SendAcknowledgements);
            Assert.Equal("Terrebonne Parish\nLafourche Parish", s.AreasServedText);
        }
    }
}
