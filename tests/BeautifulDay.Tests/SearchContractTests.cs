using BeautifulDay.Web.SearchContract;

namespace BeautifulDay.Tests;

/// <summary>The 17 test vectors of docs/contracts/SEARCH_URL_CONTRACT.md section 7, each as structured input and the exact expected link.</summary>
public class SearchContractVectorTests
{
    private const string Base = "https://search.example.com";
    private const string Platform = "https://platform.example.com";

    private static string Fields(params string[] nameValue)
    {
        var pairs = new List<KeyValuePair<string, string>>();
        for (var i = 0; i < nameValue.Length; i += 2) pairs.Add(new(nameValue[i], nameValue[i + 1]));
        return SearchQueryWriter.Write(pairs);
    }

    private static SearchTarget Target(string baseUrl = Base, string account = "", bool returnUrl = true) => new(baseUrl, account, returnUrl);

    public static TheoryData<int, string, string> Vectors() => new()
    {
        { 1, SearchLinkBuilder.Home(Target()), "https://search.example.com/" },
        { 2, SearchLinkBuilder.Results(Target(), Fields()), "https://search.example.com/search" },
        { 3, SearchLinkBuilder.Results(Target(), Fields("city", "Houma")), "https://search.example.com/search?city=Houma" },
        { 4, SearchLinkBuilder.Results(Target(), Fields("city", "Bayou Cane", "maxPrice", "200000")), "https://search.example.com/search?city=Bayou%20Cane&maxPrice=200000" },
        { 5, SearchLinkBuilder.Results(Target(), Fields("maxPrice", "200000", "city", "Houma,Thibodaux")), "https://search.example.com/search?city=Houma,Thibodaux&maxPrice=200000" },
        { 6, SearchLinkBuilder.Results(Target(), Fields("minPrice", "350000", "maxPrice", "200000")), "https://search.example.com/search?minPrice=200000&maxPrice=350000" },
        { 7, SearchLinkBuilder.Results(Target(), Fields("beds", "3", "sort", "newest", "view", "list", "page", "1")), "https://search.example.com/search?beds=3" },
        { 8, SearchLinkBuilder.Results(Target(), Fields("features", "waterfront", "type", "land,house")), "https://search.example.com/search?type=house,land&features=waterfront" },
        { 9, SearchLinkBuilder.Results(Target(), Fields("ours", "1")), "https://search.example.com/search?ours=1" },
        { 10, SearchLinkBuilder.Results(Target(), Fields("q", "70360", "foo", "1")), "https://search.example.com/search?q=70360" },
        { 11, SearchLinkBuilder.Results(Target(Platform, "beautifulday"), Fields("city", "Houma")), "https://platform.example.com/search?city=Houma&account=beautifulday" },
        { 12, SearchLinkBuilder.Results(Target(), Fields("city", "Houma"), "https://www.example-realty.com/areas/houma?x=1"), "https://search.example.com/search?city=Houma&returnUrl=https%3A%2F%2Fwww.example-realty.com%2Fareas%2Fhouma%3Fx%3D1" },
        { 13, SearchLinkBuilder.Home(Target(), "https://www.example-realty.com/"), "https://search.example.com/?returnUrl=https%3A%2F%2Fwww.example-realty.com%2F" },
        { 14, SearchLinkBuilder.Preset(Target(), "bayou-cane", Fields("maxPrice", "250000")), "https://search.example.com/homes/bayou-cane?maxPrice=250000" },
        { 15, SearchLinkBuilder.Listing(Target(), "SAMPLE-000123"), "https://search.example.com/listing/SAMPLE-000123" },
        { 16, SearchLinkBuilder.Results(Target(Platform, "beautifulday"), Fields("city", "Houma"), "https://www.example-realty.com/"), "https://platform.example.com/search?city=Houma&account=beautifulday&returnUrl=https%3A%2F%2Fwww.example-realty.com%2F" },
        { 17, SearchLinkBuilder.Results(Target(), Fields("city", "Houma"), "http://www.example-realty.com/"), "https://search.example.com/search?city=Houma" },
    };

    [Theory, MemberData(nameof(Vectors))]
    public void Vector(int number, string actual, string expected)
    {
        Assert.True(number is >= 1 and <= 17);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void All_seventeen_vectors_are_present() => Assert.Equal(17, Vectors().Count);

    [Fact]
    public void The_same_vectors_hold_when_the_query_is_parsed_from_text()
    {
        Assert.Equal("city=Houma,Thibodaux&maxPrice=200000", SearchQueryWriter.Canonicalize("maxPrice=200000&city=Houma,Thibodaux").Query);
        Assert.Equal("minPrice=200000&maxPrice=350000", SearchQueryWriter.Canonicalize("minPrice=350000&maxPrice=200000").Query);
        Assert.Equal("type=house,land&features=waterfront", SearchQueryWriter.Canonicalize("features=waterfront&type=land,house").Query);
        Assert.Equal("q=70360", SearchQueryWriter.Canonicalize("q=70360&foo=1").Query);
        Assert.Equal("beds=3", SearchQueryWriter.Canonicalize("beds=3&sort=newest&view=list&page=1").Query);
    }
}

public class SearchQueryWriterTests
{
    private static string W(params string[] nameValue)
    {
        var pairs = new List<KeyValuePair<string, string>>();
        for (var i = 0; i < nameValue.Length; i += 2) pairs.Add(new(nameValue[i], nameValue[i + 1]));
        return SearchQueryWriter.Write(pairs);
    }

    private static string C(string query) => SearchQueryWriter.Canonicalize(query).Query!;

    [Fact]
    public void Plus_is_a_space_and_percent_2C_stays_inside_one_item()
    {
        Assert.Equal("city=Bayou%20Cane", C("city=Bayou+Cane"));
        Assert.Equal("city=Houma%2C%20LA,Bayou%20Cane", C("city=Houma%2C+LA,Bayou+Cane"));
    }

    [Fact]
    public void The_first_non_empty_occurrence_of_a_name_wins() => Assert.Equal("city=Thibodaux", C("city=&city=Thibodaux&city=Houma"));

    [Fact]
    public void An_undecodable_part_is_used_as_written() => Assert.Equal("q=100%25%25", C("q=100%%"));

    [Fact]
    public void Enum_values_are_lower_cased_deduplicated_ordered_and_unknown_ones_dropped()
    {
        Assert.Equal("type=house,condo", W("type", "CONDO,House,house,spaceship"));
        Assert.Equal("", W("type", "spaceship"));
        Assert.Equal("features=waterfront,pool,fenced", W("features", "fenced,Pool,waterfront"));
    }

    [Fact]
    public void Status_active_alone_or_empty_is_omitted_otherwise_written()
    {
        Assert.Equal("", W("status", "active"));
        Assert.Equal("", W("status", "bogus"));
        Assert.Equal("status=active,pending", W("status", "pending,ACTIVE"));
        Assert.Equal("status=sold", W("status", "sold"));
    }

    [Theory]
    [InlineData("minPrice", "-5", "minPrice=0")]
    [InlineData("maxPrice", "5000000000", "maxPrice=1000000000")]
    [InlineData("beds", "50", "beds=20")]
    [InlineData("maxSqft", "999999", "maxSqft=100000")]
    [InlineData("minYear", "1000", "minYear=1700")]
    [InlineData("maxYear", "9999", "maxYear=2100")]
    [InlineData("stories", "99", "stories=10")]
    [InlineData("garage", "99", "garage=10")]
    [InlineData("days", "0", "days=1")]
    [InlineData("days", "99999", "days=3650")]
    [InlineData("page", "99999", "page=10000")]
    [InlineData("page", "0", "")]
    [InlineData("page", "1", "")]
    [InlineData("page", "2", "page=2")]
    [InlineData("beds", "3.9", "beds=3")]
    [InlineData("beds", "many", "")]
    public void Whole_numbers_are_clamped_and_floored(string name, string value, string expected) => Assert.Equal(expected, W(name, value));

    [Theory]
    [InlineData("baths", "2.50", "baths=2.5")]
    [InlineData("baths", "3.0", "baths=3")]
    [InlineData("baths", "2.25", "baths=2.3")]
    [InlineData("baths", "99", "baths=20")]
    [InlineData("minLot", "0.25000", "minLot=0.25")]
    [InlineData("maxLot", "0.12345", "maxLot=0.1235")]
    [InlineData("maxLot", "200000", "maxLot=100000")]
    public void Decimals_are_clamped_rounded_and_written_without_trailing_zeros(string name, string value, string expected) => Assert.Equal(expected, W(name, value));

    [Theory]
    [InlineData("minLot", "5", "maxLot", "1", "minLot=1&maxLot=5")]
    [InlineData("minYear", "2000", "maxYear", "1990", "minYear=1990&maxYear=2000")]
    [InlineData("minSqft", "3000", "maxSqft", "1000", "minSqft=1000&maxSqft=3000")]
    public void Inverted_ranges_are_swapped(string a, string av, string b, string bv, string expected) => Assert.Equal(expected, W(a, av, b, bv));

    [Fact]
    public void Flags_are_written_only_when_exactly_1()
    {
        Assert.Equal("open=1&reduced=1&ours=1", W("ours", "1", "reduced", "1", "open", "1"));
        Assert.Equal("", W("open", "true", "reduced", "yes", "ours", "2"));
        Assert.Equal("", W("open", " 0"));
    }

    [Fact]
    public void Bbox_is_four_numbers_clamped_rounded_and_ordered()
    {
        Assert.Equal("bbox=-91,29,-90,30", W("bbox", "-91,29,-90,30"));
        Assert.Equal("bbox=-91.123457,29,-90,30.5", W("bbox", "-91.1234567,30.5,-90,29"));
        Assert.Equal("bbox=-180,-90,180,90", W("bbox", "-500,-100,500,100"));
        Assert.Equal("", W("bbox", "1,2,3"));
        Assert.Equal("", W("bbox", "a,b,c,d"));
    }

    [Fact]
    public void Sort_and_view_defaults_and_unknown_values_are_omitted()
    {
        Assert.Equal("", W("sort", "newest", "view", "list"));
        Assert.Equal("", W("sort", "random", "view", "tiles"));
        Assert.Equal("sort=price-asc&view=map", W("view", "MAP", "sort", "Price-Asc"));
    }

    [Fact]
    public void Text_lists_keep_order_drop_empties_and_stop_at_twenty_items()
    {
        var items = string.Join(",", Enumerable.Range(1, 21).Select(i => "c" + i));
        var written = W("city", items);
        Assert.Equal(20, written["city=".Length..].Split(',').Length);
        Assert.EndsWith(",c20", written);
        Assert.Equal("city=b,a", W("city", "b,,a,"));
    }

    [Fact]
    public void Text_is_cleaned_trimmed_and_cut()
    {
        Assert.Equal("q=ab", W("q", "a\u0001b"));
        Assert.Equal("q=" + new string('x', 200), W("q", new string('x', 300)));
        Assert.Equal("city=" + new string('y', 100), W("city", new string('y', 150)));
        Assert.Equal("", W("q", "   "));
    }

    [Fact]
    public void Unknown_names_account_and_return_url_are_dropped() => Assert.Equal("", W("foo", "1", "account", "x", "returnUrl", "https://a.example/"));
}

public class SearchCanonicalizeTests
{
    private static CanonicalResult C(string? input) => SearchQueryWriter.Canonicalize(input);

    [Fact]
    public void Blank_clears_without_an_error()
    {
        Assert.Equal(new CanonicalResult("", null), C(null));
        Assert.Equal(new CanonicalResult("", null), C("   "));
    }

    [Fact]
    public void Too_long_or_with_a_line_break_is_refused()
    {
        Assert.Equal("That is too long to be a search link.", C("city=" + new string('a', 2001)).Error);
        Assert.Equal("Remove the line breaks and try again.", C("city=Houma\nbeds=3").Error);
    }

    [Fact]
    public void Http_is_refused() => Assert.Equal("The address must start with https://.", C("http://search.example.com/search?city=Houma").Error);

    [Theory]
    [InlineData("https://search.example.com/")]
    [InlineData("https://search.example.com/search/extra")]
    [InlineData("https://search.example.com/my/saved")]
    [InlineData("https://")]
    public void An_https_address_with_another_path_is_refused(string input) =>
        Assert.Equal("Paste a search results address (one whose path is /search), or just the part after the question mark.", C(input).Error);

    [Theory]
    [InlineData("https://search.example.com/homes/bayou-cane?maxPrice=1")]
    [InlineData("https://search.example.com/listing/ABC-1")]
    public void Preset_and_listing_addresses_get_their_own_message(string input) =>
        Assert.StartsWith("Preset and listing pages cannot be stored here.", C(input).Error);

    [Theory]
    [InlineData("city=Houma&maxPrice=200000", "city=Houma&maxPrice=200000")]
    [InlineData("?city=Houma&maxPrice=200000", "city=Houma&maxPrice=200000")]
    [InlineData("https://search.example.com/search?maxPrice=200000&city=Houma", "city=Houma&maxPrice=200000")]
    [InlineData("https://anything.example.org/search?beds=3#top", "beds=3")]
    [InlineData("https://search.example.com/search", "")]
    [InlineData("city=Houma&account=x&returnUrl=https%3A%2F%2Fa.example%2F&page=3&foo=1", "city=Houma")]
    public void A_query_or_a_results_address_becomes_the_canonical_form(string input, string expected)
    {
        var result = C(input);
        Assert.Null(result.Error);
        Assert.Equal(expected, result.Query);
    }

    [Theory]
    [InlineData("foo=1&bar=2")]
    [InlineData("account=x&page=2")]
    public void Text_with_parameters_but_no_recognized_filter_is_refused(string input) =>
        Assert.Equal("No search filter was recognized in that text. Check the parameter names against the search site's address.", C(input).Error);

    [Theory]
    [InlineData("city=Houma,Bayou+Cane&type=land,house&minLot=0.50&sort=PRICE-ASC&bbox=-91.5,29,-90,30")]
    [InlineData("https://search.example.com/search?q=70360&status=sold,pending&baths=2.50&open=1")]
    public void The_canonical_output_is_idempotent(string input)
    {
        var once = C(input).Query!;
        Assert.Equal(once, C(once).Query);
    }
}
