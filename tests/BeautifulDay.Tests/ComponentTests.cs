using BeautifulDay.Web.Components.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BeautifulDay.Tests;

/// <summary>A navigation manager that stands at one page, for components that read the address.</summary>
internal sealed class TestNavigation : NavigationManager
{
    public TestNavigation() => Initialize("https://example.test/", "https://example.test/page");
}

public class ComponentTests
{
    private static async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        await using var sp = new ServiceCollection().AddLogging().AddClassicTheme().AddSingleton<Microsoft.Extensions.Configuration.IConfiguration>(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build()).AddSingleton<NavigationManager, TestNavigation>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(sp, sp.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));
            return output.ToHtmlString();
        });
    }

    [Fact]
    public async Task Hero_without_image_is_text_only_and_emits_no_img()
    {
        var html = await RenderAsync<Hero>(new() { ["Headline"] = "Hello", ["Body"] = "World" });
        Assert.Contains("hero--text", html);
        Assert.DoesNotContain("<img", html);
        Assert.Contains("<h1><span class=\"hero__line\">Hello</span></h1>", html);
        Assert.DoesNotContain("actions", html);
    }

    [Fact]
    public async Task Hero_with_image_is_full_bleed_with_dimensions()
    {
        var html = await RenderAsync<Hero>(new() { ["Headline"] = "Hello", ["ImageSrc"] = "/a.webp", ["ImageWidth"] = 800, ["ImageHeight"] = 600, ["ImageAlt"] = "A porch" });
        Assert.Contains("hero--photo", html);
        Assert.Contains("width=\"800\"", html);
        Assert.Contains("alt=\"A porch\"", html);
    }

    [Fact]
    public async Task ClosingBand_renders_nothing_when_blank_and_no_button_without_actions()
    {
        Assert.Equal("", (await RenderAsync<ClosingBand>(new())).Trim());
        var html = await RenderAsync<ClosingBand>(new() { ["Headline"] = "H" });
        Assert.Contains("surface-linen", html);
        Assert.DoesNotContain("class=\"actions\"", html);
    }

    [Fact]
    public async Task Breadcrumbs_mark_the_last_crumb_current_and_render_nothing_when_empty()
    {
        Assert.Equal("", (await RenderAsync<Breadcrumbs>(new())).Trim());
        var html = await RenderAsync<Breadcrumbs>(new() { ["Items"] = new List<Breadcrumbs.Crumb> { new("Guides", "/guides"), new("Flood") } });
        Assert.Contains("<ol", html);
        Assert.Contains("href=\"/guides\"", html);
        Assert.Contains("aria-current=\"page\">Flood", html);
    }

    [Fact]
    public async Task ExternalLink_names_its_destination()
    {
        var html = await RenderAsync<ExternalLink>(new() { ["Href"] = "https://example.test/", ["Destination"] = "Example", ["ChildContent"] = (RenderFragment)(b => b.AddContent(0, "Go")) });
        Assert.Contains("rel=\"noopener noreferrer\"", html);
        Assert.Contains("(Example, external site)", html);
    }
}
