using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;

namespace BeautifulDay.Tests;

public class SearchLinksTests
{
    [Theory]
    [InlineData("", "", null)]
    [InlineData("https://search.example.com", "", "https://search.example.com/")]
    [InlineData("https://search.example.com", "abc 1", "https://search.example.com/?account=abc%201")]
    [InlineData("http://search.example.com", "", null)]
    [InlineData("https://search.example.com/path", "", null)]
    public void Home_builds_only_from_a_valid_https_origin(string baseUrl, string key, string? expected)
    {
        Assert.Equal(expected, SearchLinks.Home(new SiteSettings { SearchBaseUrl = baseUrl, SearchAccountKey = key }));
    }
}
