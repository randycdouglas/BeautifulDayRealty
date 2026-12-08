using System.Reflection;
using System.Text.RegularExpressions;
using BeautifulDay.Web.Components.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;

namespace BeautifulDay.Tests;

public class AdminGuardTests
{
    private static string Web(string rel) => RepoRoot.Combine(["src", "BeautifulDay.Web", .. rel.Split('/')]);

    private static IEnumerable<Type> AdminRoutables() =>
        typeof(Program).Assembly.GetTypes()
            .Where(t => typeof(IComponent).IsAssignableFrom(t))
            .Where(t => t.GetCustomAttributes<RouteAttribute>().Any(r => r.Template.StartsWith("/admin") || r.Template.StartsWith("/account")));

    [Fact]
    public void Every_admin_and_account_page_requires_the_Admin_role_except_the_sign_in_page()
    {
        var types = AdminRoutables().ToList();
        Assert.True(types.Count >= 14, "expected the admin pages to be found, got " + types.Count);
        foreach (var type in types)
        {
            var routes = type.GetCustomAttributes<RouteAttribute>().Select(r => r.Template).ToList();
            if (type == typeof(Login))
            {
                Assert.Equal(["/account/login"], routes);
                Assert.Empty(type.GetCustomAttributes<AuthorizeAttribute>());
                continue;
            }
            var authorize = type.GetCustomAttributes<AuthorizeAttribute>().ToList();
            Assert.True(authorize.Count == 1 && authorize[0].Roles == "Admin", $"{type.Name} ({string.Join(", ", routes)}) must carry [Authorize(Roles = \"Admin\")]");
        }
    }

    [Fact]
    public void Every_admin_page_uses_the_admin_layout_and_nothing_outside_the_admin_folder_routes_to_admin()
    {
        foreach (var type in AdminRoutables())
        {
            Assert.Equal(typeof(AdminLayout), type.GetCustomAttribute<LayoutAttribute>()?.LayoutType);
        }
        var outside = Directory.EnumerateFiles(Web("Components"), "*.razor", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}Admin{Path.DirectorySeparatorChar}"))
            .Where(f => Regex.IsMatch(File.ReadAllText(f), @"@page\s+""/(admin|account)"))
            .ToList();
        Assert.Empty(outside);
    }

    [Fact]
    public void The_admin_stylesheet_uses_tokens_only_and_loads_nothing_from_elsewhere()
    {
        var css = File.ReadAllText(Web("wwwroot/css/admin.css"));
        Assert.DoesNotMatch(@"#[0-9a-fA-F]{3,8}\b", css);
        Assert.DoesNotMatch(@"\b(rgb|rgba|hsl|hsla)\(", css);
        Assert.DoesNotContain("http", css);
        Assert.DoesNotContain("@import", css);
        Assert.DoesNotContain("font-family: '", css);
        Assert.DoesNotMatch(@"font-family:\s*(?!var\()", css);
        Assert.DoesNotContain("admin.css", File.ReadAllText(Web("wwwroot/css/site.css")));
    }

    [Fact]
    public void Admin_pages_ship_no_script_and_no_interactive_render_mode()
    {
        foreach (var file in Directory.EnumerateFiles(Web("Components/Admin"), "*.razor"))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("<script", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("@rendermode", text);
            Assert.DoesNotContain("@onclick", text);
            Assert.DoesNotMatch(@"\sstyle\s*=", text);
        }
    }

    [Fact]
    public void Only_the_packages_the_architecture_names_are_referenced()
    {
        var packages = Regex.Matches(File.ReadAllText(Web("BeautifulDay.Web.csproj")), @"<PackageReference Include=""([^""]+)""")
            .Select(m => m.Groups[1].Value).Order().ToList();
        Assert.Equal(
        [
            "Microsoft.AspNetCore.Identity.EntityFrameworkCore",
            "Microsoft.EntityFrameworkCore.Design",
            "Microsoft.EntityFrameworkCore.SqlServer",
            "SkiaSharp",
        ], packages);
    }

    [Fact]
    public void The_first_admin_runs_after_the_seed_in_every_environment()
    {
        var program = File.ReadAllText(Web("Program.cs"));
        Assert.Matches(@"MigrateAndSeedAsync\(app\.Services, config\);\s*await AdminBootstrap\.RunAsync", program);
        Assert.Matches(@"Seeder\.SeedAsync\(app\.Services, config\);\s*await AdminBootstrap\.RunAsync", program);
        var order = new[] { "UseStatusCodePagesWithReExecute", "UseAdminPathRules", "UseAuthentication", "UseAuthorization", "UseAntiforgery" }.Select(m => program.IndexOf(m, StringComparison.Ordinal)).ToList();
        Assert.All(order, i => Assert.True(i > 0));
        Assert.Equal(order.Order(), order);
    }

    [Fact]
    public void No_credential_value_is_written_to_a_tracked_settings_file()
    {
        foreach (var file in Directory.EnumerateFiles(Web(""), "appsettings*.json"))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotMatch(@"""Password""\s*:\s*""[^""]+""", text);
            Assert.DoesNotMatch(@"""Email""\s*:\s*""[^""]+@", text);
        }
    }
}
