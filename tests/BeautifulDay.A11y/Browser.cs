using Microsoft.Extensions.DependencyInjection;
using BeautifulDay.Tests;
using Microsoft.Playwright;
using Xunit.Sdk;

namespace BeautifulDay.A11y;

/// <summary>[Fact] that is skipped, with a reason, when the Playwright Chromium download is not installed.</summary>
public sealed class ChromiumFactAttribute : FactAttribute
{
    public ChromiumFactAttribute()
    {
        if (!ChromiumInstalled())
        {
            Skip = "Playwright Chromium is not installed. Run: pwsh tests/BeautifulDay.A11y/bin/Debug/net10.0/playwright.ps1 install chromium";
        }
    }

    public static bool ChromiumInstalled()
    {
        var root = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH");
        if (string.IsNullOrEmpty(root))
        {
            root = Path.Combine(
                OperatingSystem.IsWindows() ? Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? "" : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache"),
                "ms-playwright");
        }
        return Directory.Exists(root) && Directory.EnumerateDirectories(root, "chromium-*").Any();
    }
}

/// <summary>Runs the site on a real Kestrel port (Playwright cannot talk to the in-memory test server).</summary>
public sealed class Site<TFactory> : IAsyncLifetime where TFactory : SiteFactory, new()
{
    private IPlaywright? playwright;
    public TFactory Factory { get; } = new();
    public IBrowser Browser { get; private set; } = default!;
    public string BaseUrl { get; private set; } = "";

    public async Task InitializeAsync()
    {
        Factory.UseKestrel(0);
        Factory.StartServer();
        BaseUrl = Factory.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>().Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()!.Addresses.First().Replace("[::]", "localhost").Replace("0.0.0.0", "localhost").Replace("127.0.0.1", "localhost").TrimEnd('/');
        if (!ChromiumFactAttribute.ChromiumInstalled()) return;
        playwright = await Playwright.CreateAsync();
        Browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
    }

    public async Task DisposeAsync()
    {
        if (Browser is not null) await Browser.CloseAsync();
        playwright?.Dispose();
        Factory.Dispose();
    }

    public async Task<IPage> OpenAsync(string path, int width = 1280, int height = 900, bool javaScript = true)
    {
        var context = await Browser.NewContextAsync(new()
        {
            ViewportSize = new() { Width = width, Height = height },
            JavaScriptEnabled = javaScript,
            IgnoreHTTPSErrors = true,
        });
        var page = await context.NewPageAsync();
        await page.GotoAsync(BaseUrl + path);
        return page;
    }
}

/// <summary>
/// Waits for CSS transitions to finish before a measurement. Links, buttons and the menu button fade colors over 0.2 s; axe reads the
/// color it sees at that instant, so a check right after a click or hover can catch a half-faded color and report a false contrast failure.
/// </summary>
public static class Settle
{
    public static async Task AnimationsAsync(IPage page)
    {
        await page.Mouse.MoveAsync(0, 0); // nothing under the pointer is left mid-hover
        await page.WaitForFunctionAsync("() => document.getAnimations().every(a => a.playState !== 'running')", null, new() { Timeout = 5000 });
    }
}
