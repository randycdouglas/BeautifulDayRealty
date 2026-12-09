using BeautifulDay.Web.Data;
using BeautifulDay.Web.SearchContract;

namespace BeautifulDay.Tests;

public class SearchLinkBuilderTests
{
    private static SiteSettings S(string baseUrl, string key = "", bool ret = true) => new() { SearchBaseUrl = baseUrl, SearchAccountKey = key, SearchSendReturnUrl = ret };

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("http://search.example.com")]
    [InlineData("https://search.example.com/path")]
    [InlineData("https://search.example.com/")]
    [InlineData("search.example.com")]
    public void No_usable_origin_gives_no_target(string baseUrl) => Assert.Null(SearchTarget.From(S(baseUrl)));

    [Fact]
    public void A_valid_origin_gives_a_target_with_trimmed_input()
    {
        var t = SearchTarget.From(S("  https://search.example.com ", "  Beautiful-Day_1 "));
        Assert.Equal(new SearchTarget("https://search.example.com", "beautiful-day_1", true), t);
    }

    [Theory]
    [InlineData("abc 1", "")]
    [InlineData("a/b", "")]
    [InlineData("é", "")]
    [InlineData("", "")]
    [InlineData("ABC", "abc")]
    public void Account_keys_of_the_wrong_shape_are_treated_as_blank(string key, string expected) =>
        Assert.Equal(expected, SearchTarget.From(S("https://s.example.com", key))!.AccountKey);

    [Fact]
    public void A_sixty_five_character_key_is_blank_and_sixty_four_is_kept()
    {
        Assert.Equal("", SearchTarget.From(S("https://s.example.com", new string('a', 65)))!.AccountKey);
        Assert.Equal(new string('a', 64), SearchTarget.From(S("https://s.example.com", new string('a', 64)))!.AccountKey);
    }

    [Theory]
    [InlineData("https://www.example.com/a", true)]
    [InlineData("http://www.example.com/a", false)]
    [InlineData("https://192.168.0.1/a", false)]
    [InlineData("https://[::1]/a", false)]
    [InlineData("https://localhost/a", false)]
    [InlineData("https://printer.local/a", false)]
    [InlineData("https://db.internal/a", false)]
    [InlineData("https://user:pw@www.example.com/a", false)]
    [InlineData("/relative", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Acceptable_return_urls(string? url, bool expected) => Assert.Equal(expected, SearchLinkBuilder.IsAcceptableReturnUrl(url));

    [Fact]
    public void A_return_url_over_2000_characters_is_refused()
    {
        var prefix = "https://www.example.com/";
        Assert.True(SearchLinkBuilder.IsAcceptableReturnUrl(prefix + new string('a', 2000 - prefix.Length)));
        Assert.False(SearchLinkBuilder.IsAcceptableReturnUrl(prefix + new string('a', 2001 - prefix.Length)));
        Assert.False(SearchLinkBuilder.IsAcceptableReturnUrl("https://www.example.com/a\u0001b"));
    }

    [Theory]
    [InlineData("https://www.example.com", "/communities/houma", "https://www.example.com/communities/houma")]
    [InlineData("https://www.example.com/", "communities/houma?x=1#top", "https://www.example.com/communities/houma")]
    [InlineData("https://www.example.com", "/", "https://www.example.com/")]
    [InlineData("https://www.example.com", "", "https://www.example.com/")]
    [InlineData("https://localhost:7101", "/buy", null)]
    [InlineData("", "/buy", null)]
    [InlineData(null, "/buy", null)]
    public void Return_url_for_a_page_is_the_origin_plus_the_path_only(string? origin, string path, string? expected) =>
        Assert.Equal(expected, SearchLinkBuilder.ReturnUrlFor(origin, path));

    private const string Ret = "https://www.example.com/x";
    private const string EncodedRet = "returnUrl=https%3A%2F%2Fwww.example.com%2Fx";

    [Fact]
    public void Separators_are_question_mark_first_then_ampersand_for_every_combination()
    {
        var plain = new SearchTarget("https://s.example.com", "", true);
        var account = plain with { AccountKey = "k" };
        Assert.Equal("https://s.example.com/search", SearchLinkBuilder.Results(plain, ""));
        Assert.Equal("https://s.example.com/search?beds=3", SearchLinkBuilder.Results(plain, "beds=3"));
        Assert.Equal("https://s.example.com/search?" + EncodedRet, SearchLinkBuilder.Results(plain, null, Ret));
        Assert.Equal("https://s.example.com/search?beds=3&" + EncodedRet, SearchLinkBuilder.Results(plain, "beds=3", Ret));
        Assert.Equal("https://s.example.com/search?account=k", SearchLinkBuilder.Results(account, null));
        Assert.Equal("https://s.example.com/search?account=k&" + EncodedRet, SearchLinkBuilder.Results(account, null, Ret));
        Assert.Equal("https://s.example.com/search?beds=3&account=k", SearchLinkBuilder.Results(account, "beds=3"));
        Assert.Equal("https://s.example.com/search?beds=3&account=k&" + EncodedRet, SearchLinkBuilder.Results(account, "beds=3", Ret));
        Assert.Equal("https://s.example.com/?account=k", SearchLinkBuilder.Home(account));
    }

    [Fact]
    public void The_return_url_is_left_off_when_the_setting_is_off()
    {
        var off = new SearchTarget("https://s.example.com", "", false);
        Assert.Equal("https://s.example.com/", SearchLinkBuilder.Home(off, Ret));
    }

    [Fact]
    public void Preset_and_listing_encode_their_path_segments_and_refuse_blanks()
    {
        var t = new SearchTarget("https://s.example.com", "", true);
        Assert.Equal("https://s.example.com/homes/a%20b", SearchLinkBuilder.Preset(t, "a b"));
        Assert.Equal("https://s.example.com/listing/ID%2F1/12-main-st", SearchLinkBuilder.Listing(t, "ID/1", "12-main-st"));
        Assert.Throws<ArgumentException>(() => SearchLinkBuilder.Preset(t, " "));
        Assert.Throws<ArgumentException>(() => SearchLinkBuilder.Listing(t, ""));
    }
}
