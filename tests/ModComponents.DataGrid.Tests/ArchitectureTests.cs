using System.Reflection;

namespace ModComponents.DataGrid.Tests;

/// <summary>Rules that keep the package what the spec says it is. A violation fails the suite instead of waiting for review.</summary>
public class ArchitectureTests
{
    private static readonly Assembly Grid = typeof(ModDataGrid<,>).Assembly;

    // Every public type is a commitment. Adding one means adding it here, in the same change.
    private static readonly string[] ReviewedPublicTypes =
    [
        "ModComponents.DataGrid.GridColumnDefinition`1",
        "ModComponents.DataGrid.GridColumnFixedPosition",
        "ModComponents.DataGrid.GridColumnType",
        "ModComponents.DataGrid.GridDensity",
        "ModComponents.DataGrid.GridPage`1",
        "ModComponents.DataGrid.GridSort",
        "ModComponents.DataGrid.GridSortIconStyle",
        "ModComponents.DataGrid.GridTextAlignment",
        "ModComponents.DataGrid.GridViewState",
        "ModComponents.DataGrid.IGridDataSource`1",
        "ModComponents.DataGrid.InMemoryGridDataSource`1",
        "ModComponents.DataGrid.ModDataGrid`2",
        "ModComponents.DataGrid.SortDirection"
    ];

    [Test]
    public void The_public_surface_is_exactly_the_reviewed_list()
    {
        var actual = Grid.GetExportedTypes().Select(t => t.FullName!).Order(StringComparer.Ordinal).ToArray();
        Assert.That(actual, Is.EqualTo(ReviewedPublicTypes.Order(StringComparer.Ordinal).ToArray()));
    }

    [Test]
    public void The_core_depends_only_on_Blazor_and_the_framework()
    {
        // The zero-dependency rule: no CSS framework, no icon package, no JavaScript package, no third-party NuGet package.
        var allowed = new[] { "System", "Microsoft.AspNetCore.Components", "Microsoft.AspNetCore.Components.Web", "Microsoft.JSInterop", "netstandard", "mscorlib" };
        var outside = Grid.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => !n.StartsWith("System.", StringComparison.Ordinal) && !allowed.Contains(n))
            .ToArray();

        Assert.That(outside, Is.Empty, "referenced assemblies outside Blazor and the framework: " + string.Join(", ", outside));
    }

    [Test]
    public void The_stylesheet_and_script_ship_as_static_web_assets()
    {
        var root = FindRepoRoot();
        Assert.That(File.Exists(Path.Combine(root, "src", "ModComponents.DataGrid", "wwwroot", "mod-datagrid.css")));
        Assert.That(File.Exists(Path.Combine(root, "src", "ModComponents.DataGrid", "wwwroot", "mod-datagrid.js")));
    }

    [Test]
    public void The_stylesheet_keeps_to_its_namespace()
    {
        // Every class starts with mod-, every custom property with --mod- or --_ (private to the grid), all inside layers.
        var css = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "ModComponents.DataGrid", "wwwroot", "mod-datagrid.css"));
        css = System.Text.RegularExpressions.Regex.Replace(css, @"/\*.*?\*/", "", System.Text.RegularExpressions.RegexOptions.Singleline);

        var classes = System.Text.RegularExpressions.Regex.Matches(css, @"(?<![\w-])\.([A-Za-z_][\w-]*)").Select(m => m.Groups[1].Value).Distinct();
        Assert.That(classes.Where(c => !c.StartsWith("mod-", StringComparison.Ordinal)), Is.Empty);

        var properties = System.Text.RegularExpressions.Regex.Matches(css, @"(?<![\w-])(--[\w-]+)\s*:").Select(m => m.Groups[1].Value).Distinct();
        Assert.That(properties.Where(p => !p.StartsWith("--mod-", StringComparison.Ordinal) && !p.StartsWith("--_", StringComparison.Ordinal)), Is.Empty);

        Assert.That(css, Does.Contain("@layer mod.tokens, mod.components;"));
        Assert.That(css, Does.Not.Contain("@import"));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ModComponents.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
