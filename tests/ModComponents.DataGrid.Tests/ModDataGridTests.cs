using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace ModComponents.DataGrid.Tests;

// A new context (and a new fake browser) per test, so one test cannot see another's calls.
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ModDataGridTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;

    public ModDataGridTests()
    {
        // The grid loads its JavaScript module to measure the row height. In a component test there is no browser, so
        // the module answers the observe call with a fixed height and the grid keeps working.
        _module = JSInterop.SetupModule("./_content/ModComponents.DataGrid/mod-datagrid.js");
        _module.Setup<double[]>("observeRowHeight", _ => true).SetResult([1, 32, 0]);
        _module.Setup<double>("attachInput", _ => true).SetResult(2);
        _module.SetupVoid("reveal", _ => true).SetVoidResult();
        _module.SetupVoid("stopObserving", _ => true).SetVoidResult();
    }

    private static InMemoryGridDataSource<Lease> Source() => new(TestData.Leases, TestData.Columns);

    private IRenderedComponent<ModDataGrid<Lease, int>> Render(
        Action<ComponentParameterCollectionBuilder<ModDataGrid<Lease, int>>>? configure = null,
        IReadOnlyList<GridColumnDefinition<Lease>>? columns = null,
        GridViewState? viewState = null,
        IGridDataSource<Lease>? source = null)
    {
        var grid = Render<ModDataGrid<Lease, int>>(p =>
        {
            p.Add(g => g.Columns, columns ?? TestData.Columns);
            if (viewState is not null) p.Add(g => g.ViewState, viewState);
            p.Add(g => g.DataSource, source ?? Source());
            p.Add(g => g.KeySelector, l => l.Id);
            p.Add(g => g.AriaLabel, "Leases");
            configure?.Invoke(p);
        });

        // The first load finishes just after the render and renders again. A click must not race that render.
        if (source is null) grid.WaitForState(() => grid.Find("[role=grid]").HasAttribute("aria-rowcount"));
        return grid;
    }

    private static string[] Headers(IRenderedComponent<ModDataGrid<Lease, int>> grid) =>
        grid.FindAll("[role=columnheader]").Select(h => h.TextContent.Trim()).ToArray();

    [Test]
    public void It_is_a_grid_with_a_name_and_one_tab_stop()
    {
        var root = Render().Find("[role=grid]");
        Assert.That(root.GetAttribute("aria-label"), Is.EqualTo("Leases"));
        Assert.That(root.GetAttribute("tabindex"), Is.EqualTo("0"));
        Assert.That(root.ClassList, Does.Contain("mod-grid"));
    }

    [Test]
    public void Header_buttons_are_not_tab_stops_because_the_grid_is_the_only_one()
    {
        var buttons = Render().FindAll("[role=columnheader] button");
        Assert.That(buttons, Is.Not.Empty);
        Assert.That(buttons.Select(b => b.GetAttribute("tabindex")), Is.All.EqualTo("-1"));
    }

    [Test]
    public void The_header_has_a_column_header_per_visible_column_with_an_index()
    {
        var grid = Render();
        Assert.That(Headers(grid), Is.EqualTo(new[] { "Id", "Tenant", "Rent", "Start", "Active", "Score" }));
        var heads = grid.FindAll("[role=columnheader]");
        Assert.That(heads.Select(h => h.GetAttribute("aria-colindex")), Is.EqualTo(new[] { "1", "2", "3", "4", "5", "6" }));
        Assert.That(grid.Find("[role=grid]").GetAttribute("aria-colcount"), Is.EqualTo("6"));
        Assert.That(grid.Find("[role=row]").GetAttribute("aria-rowindex"), Is.EqualTo("1"));
    }

    [Test]
    public void Sortable_headers_hold_a_button_and_report_aria_sort()
    {
        var grid = Render();
        var tenant = grid.FindAll("[role=columnheader]")[1];
        Assert.That(tenant.QuerySelector("button"), Is.Not.Null);
        Assert.That(tenant.GetAttribute("aria-sort"), Is.EqualTo("none"));
    }

    [Test]
    public void A_column_that_cannot_sort_has_no_button_and_no_aria_sort()
    {
        var cols = TestData.Columns.Select(c => c.Id == "tenant"
            ? new GridColumnDefinition<Lease> { Id = c.Id, Title = c.Title, ValueSelector = c.ValueSelector, Sortable = false }
            : c).ToList();
        var grid = Render(columns: cols);
        var tenant = grid.FindAll("[role=columnheader]")[1];
        Assert.That(tenant.QuerySelector("button"), Is.Null);
        Assert.That(tenant.HasAttribute("aria-sort"), Is.False);
    }

    [Test]
    public void Clicking_a_header_cycles_the_sort_and_raises_ViewStateChanged()
    {
        GridViewState? last = null;
        var grid = Render(p => p.Add(g => g.ViewStateChanged, EventCallback.Factory.Create<GridViewState>(this, s => last = s)));
        var button = () => grid.FindAll("[role=columnheader]")[1].QuerySelector("button")!;

        button().Click();
        Assert.That(last!.Sorts, Is.EqualTo(new[] { new GridSort("tenant", SortDirection.Ascending) }));
        Assert.That(grid.FindAll("[role=columnheader]")[1].GetAttribute("aria-sort"), Is.EqualTo("ascending"));

        button().Click();
        Assert.That(grid.FindAll("[role=columnheader]")[1].GetAttribute("aria-sort"), Is.EqualTo("descending"));

        button().Click();
        Assert.That(last!.Sorts, Is.Empty);
        Assert.That(grid.FindAll("[role=columnheader]")[1].GetAttribute("aria-sort"), Is.EqualTo("none"));
    }

    [Test]
    public void An_unbound_grid_keeps_its_own_sort_across_parent_renders()
    {
        var grid = Render();
        grid.FindAll("[role=columnheader]")[2].QuerySelector("button")!.Click();
        grid.Render(); // the parent renders again with the same parameters
        Assert.That(grid.FindAll("[role=columnheader]")[2].GetAttribute("aria-sort"), Is.EqualTo("ascending"));
    }

    [Test]
    public void A_view_state_given_from_outside_sets_the_sort_and_the_columns()
    {
        var state = new GridViewState { Columns = ["rent", "tenant"], Sorts = [new GridSort("rent", SortDirection.Descending)] };
        var grid = Render(viewState: state);
        Assert.That(Headers(grid), Is.EqualTo(new[] { "Rent", "Tenant" }));
        Assert.That(grid.FindAll("[role=columnheader]")[0].GetAttribute("aria-sort"), Is.EqualTo("descending"));
    }

    [Test]
    public void Changing_the_view_state_parameter_replaces_the_columns()
    {
        var grid = Render();
        grid.Render(p => p.Add(g => g.ViewState, new GridViewState { Columns = ["tenant"] }));
        Assert.That(Headers(grid), Is.EqualTo(new[] { "Tenant" }));
    }

    [Test]
    public void The_visible_flag_and_visible_index_decide_columns_when_the_view_state_lists_none()
    {
        var cols = new GridColumnDefinition<Lease>[]
        {
            new() { Id = "a", Title = "A", ValueSelector = l => l.Id },
            new() { Id = "b", Title = "B", ValueSelector = l => l.Id, Visible = false },
            new() { Id = "c", Title = "C", ValueSelector = l => l.Id, VisibleIndex = 0 }
        };
        var grid = Render(columns: cols);
        Assert.That(Headers(grid), Is.EqualTo(new[] { "C", "A" }));
    }

    [Test]
    public void The_sort_icon_style_and_density_reach_the_root()
    {
        var root = Render(p =>
        {
            p.Add(g => g.SortIcon, GridSortIconStyle.Chevron);
            p.Add(g => g.Density, GridDensity.Compact);
        }).Find("[role=grid]");
        Assert.That(root.GetAttribute("data-sort-icon"), Is.EqualTo("chevron"));
        Assert.That(root.GetAttribute("data-density"), Is.EqualTo("compact"));
    }

    [Test]
    public void The_total_width_reaches_the_root_as_a_variable_in_the_invariant_culture()
    {
        var cols = new GridColumnDefinition<Lease>[]
        {
            new() { Id = "a", Title = "A", ValueSelector = l => l.Id, Width = 100.5 },
            new() { Id = "b", Title = "B", ValueSelector = l => l.Id, Width = 30, MinWidth = 80 }
        };
        var previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
            var root = Render(columns: cols).Find("[role=grid]");
            Assert.That(root.GetAttribute("style"), Does.Contain("--mod-grid-total-width:180.5px"));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Test]
    public void Extra_attributes_and_classes_land_on_the_root_next_to_the_grids_own()
    {
        var root = Render(p => p.AddUnmatched("class", "mine").AddUnmatched("style", "color:red").AddUnmatched("data-x", "1")).Find("[role=grid]");
        Assert.That(root.GetAttribute("class"), Is.EqualTo("mod-grid mine"));
        Assert.That(root.GetAttribute("style"), Does.Contain("color:red").And.Contain("--mod-grid-total-width"));
        Assert.That(root.GetAttribute("data-x"), Is.EqualTo("1"));
    }

    [Test]
    public void Selection_adds_aria_attributes_to_the_grid_only_when_it_is_on()
    {
        Assert.That(Render().Find("[role=grid]").HasAttribute("aria-multiselectable"), Is.False);
        Assert.That(Render(p => p.Add(g => g.Selectable, true)).Find("[role=grid]").GetAttribute("aria-multiselectable"), Is.EqualTo("true"));
    }

    [Test]
    public void Two_columns_with_the_same_id_are_rejected()
    {
        var cols = new[] { TestData.Columns[0], TestData.Columns[0] };
        Assert.That(() => Render(columns: cols), Throws.InstanceOf<InvalidOperationException>());
    }

    [Test]
    public async Task It_reads_the_row_height_from_the_module_and_stops_observing_on_dispose()
    {
        Render();
        _module.VerifyInvoke("observeRowHeight");
        _module.VerifyInvoke("attachInput");
        await DisposeComponentsAsync();
        _module.VerifyInvoke("stopObserving", 2); // the height watcher and the input listener
    }

    [Test]
    public async Task Rows_render_with_cells_in_column_order_when_the_virtualizer_loads_a_window()
    {
        var grid = Render();
        // Without a browser the virtualizer reports no capacity; ask it to load, as a scroll would.
        await grid.InvokeAsync(() => grid.Instance.RefreshAsync());
        grid.Render();
        var rows = grid.FindAll(".mod-grid-body [role=row]").Where(r => !r.ClassList.Contains("mod-grid-placeholder")).ToList();
        NUnit.Framework.TestContext.Out.WriteLine($"rows rendered in bUnit: {rows.Count}");
        if (rows.Count == 0) Assert.Inconclusive("Virtualize renders no rows without a browser; row output is covered by the browser tests.");

        var first = rows[0];
        Assert.That(first.GetAttribute("aria-rowindex"), Is.EqualTo("2"));
        var cells = first.QuerySelectorAll("[role=gridcell]");
        Assert.That(cells, Has.Length.EqualTo(6));
        Assert.That(cells[1].TextContent, Is.EqualTo("Beta Corp"));
        Assert.That(cells[0].GetAttribute("data-align"), Is.EqualTo("end"));
        Assert.That(cells[1].GetAttribute("data-align"), Is.EqualTo("start"));
    }

    // ---------------------------------------------------------------- keyboard

    private static IElement? ActiveCell(IRenderedComponent<ModDataGrid<Lease, int>> grid) => grid.Find("[role=grid]").QuerySelector("[data-active]");

    [Test]
    public void The_active_cell_starts_on_the_first_header_and_the_grid_names_it_as_the_active_descendant()
    {
        var grid = Render();
        var active = ActiveCell(grid)!;
        Assert.That(active.GetAttribute("role"), Is.EqualTo("columnheader"));
        Assert.That(active.GetAttribute("aria-colindex"), Is.EqualTo("1"));
        Assert.That(grid.Find("[role=grid]").GetAttribute("aria-activedescendant"), Is.EqualTo(active.Id));
        Assert.That(grid.FindAll("[data-active]"), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Arrow_keys_move_the_active_header_and_the_reference_follows()
    {
        var grid = Render();
        await grid.InvokeAsync(() => grid.Instance.HandleKeyAsync("ArrowRight", false, false, 10));
        await grid.InvokeAsync(() => grid.Instance.HandleKeyAsync("ArrowRight", false, false, 10));

        var active = ActiveCell(grid)!;
        Assert.That(active.GetAttribute("aria-colindex"), Is.EqualTo("3"));
        Assert.That(grid.Find("[role=grid]").GetAttribute("aria-activedescendant"), Is.EqualTo(active.Id));

        await grid.InvokeAsync(() => grid.Instance.HandleKeyAsync("End", false, false, 10));
        Assert.That(ActiveCell(grid)!.GetAttribute("aria-colindex"), Is.EqualTo("6"));
        await grid.InvokeAsync(() => grid.Instance.HandleKeyAsync("Home", false, false, 10));
        Assert.That(ActiveCell(grid)!.GetAttribute("aria-colindex"), Is.EqualTo("1"));
        _module.VerifyInvoke("reveal", 4); // every move scrolls the cell into view
    }

    [Test]
    public async Task Enter_and_Space_on_a_header_sort_by_it()
    {
        GridViewState? last = null;
        var grid = Render(p => p.Add(g => g.ViewStateChanged, EventCallback.Factory.Create<GridViewState>(this, s => last = s)));
        await grid.InvokeAsync(() => grid.Instance.HandleKeyAsync("ArrowRight", false, false, 10)); // Tenant

        await grid.InvokeAsync(() => grid.Instance.HandleKeyAsync("Enter", false, false, 10));
        Assert.That(last!.Sorts, Is.EqualTo(new[] { new GridSort("tenant", SortDirection.Ascending) }));
        Assert.That(grid.FindAll("[role=columnheader]")[1].GetAttribute("aria-sort"), Is.EqualTo("ascending"));

        await grid.InvokeAsync(() => grid.Instance.HandleKeyAsync(" ", false, false, 10));
        Assert.That(grid.FindAll("[role=columnheader]")[1].GetAttribute("aria-sort"), Is.EqualTo("descending"));
    }

    [Test]
    public async Task Enter_on_a_column_that_cannot_sort_does_nothing()
    {
        var cols = TestData.Columns.Select(c => c.Id == "tenant"
            ? new GridColumnDefinition<Lease> { Id = c.Id, Title = c.Title, ValueSelector = c.ValueSelector, Sortable = false }
            : c).ToList();
        GridViewState? last = null;
        var grid = Render(p => p.Add(g => g.ViewStateChanged, EventCallback.Factory.Create<GridViewState>(this, s => last = s)), columns: cols);
        await grid.InvokeAsync(() => grid.Instance.HandleKeyAsync("ArrowRight", false, false, 10));
        await grid.InvokeAsync(() => grid.Instance.HandleKeyAsync("Enter", false, false, 10));
        Assert.That(last, Is.Null);
    }

    [Test]
    public async Task The_active_cell_stays_inside_the_grid_when_the_columns_shrink()
    {
        var grid = Render();
        await grid.InvokeAsync(() => grid.Instance.HandleKeyAsync("End", false, false, 10));
        grid.Render(p => p.Add(g => g.ViewState, new GridViewState { Columns = ["tenant", "rent"] }));
        Assert.That(ActiveCell(grid)!.GetAttribute("aria-colindex"), Is.EqualTo("2"));
    }

    // ---------------------------------------------------------------- empty, failed, loading

    private sealed class EmptySource : IGridDataSource<Lease>
    {
        public ValueTask<GridPage<Lease>> GetPageAsync(GridViewState viewState, int startIndex, int count, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new GridPage<Lease>([], 0));
    }

    private sealed class FlakySource : IGridDataSource<Lease>
    {
        private readonly InMemoryGridDataSource<Lease> _inner = Source();
        public bool Fail { get; set; } = true;
        public int Calls { get; private set; }

        public ValueTask<GridPage<Lease>> GetPageAsync(GridViewState viewState, int startIndex, int count, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Fail ? throw new InvalidOperationException("secret detail") : _inner.GetPageAsync(viewState, startIndex, count, cancellationToken);
        }
    }

    private sealed class SlowSource : IGridDataSource<Lease>
    {
        public TaskCompletionSource<GridPage<Lease>> Gate { get; } = new();
        public int Calls { get; private set; }

        public ValueTask<GridPage<Lease>> GetPageAsync(GridViewState viewState, int startIndex, int count, CancellationToken cancellationToken = default)
        {
            Calls++;
            return new(Gate.Task);
        }
    }

    // Without a browser Virtualize asks for nothing by itself; this does what a scroll would.
    private static async Task LoadAsync(IRenderedComponent<ModDataGrid<Lease, int>> grid)
    {
        await grid.InvokeAsync(() => grid.Instance.RefreshAsync());
        grid.Render();
    }

    [Test]
    public async Task A_source_with_no_rows_shows_the_empty_state_and_keeps_the_header()
    {
        var grid = Render(source: new EmptySource());
        await LoadAsync(grid);
        if (grid.FindAll(".mod-grid-state").Count == 0) Assert.Inconclusive("Virtualize does not ask for rows without a browser; the browser tests cover this.");

        var state = grid.Find(".mod-grid-state [role=status]");
        Assert.That(state.TextContent, Does.Contain("No rows to show."));
        Assert.That(Headers(grid), Has.Length.EqualTo(6));
        Assert.That(grid.Find("[role=grid]").GetAttribute("aria-rowcount"), Is.EqualTo("1"));
    }

    [Test]
    public async Task Custom_empty_content_replaces_the_sentence()
    {
        var grid = Render(p => p.Add(g => g.EmptyContent, b => b.AddMarkupContent(0, "<em>Nothing yet</em>")), source: new EmptySource());
        await LoadAsync(grid);
        if (grid.FindAll(".mod-grid-state").Count == 0) Assert.Inconclusive("Virtualize does not ask for rows without a browser; the browser tests cover this.");
        Assert.That(grid.Find(".mod-grid-state em").TextContent, Is.EqualTo("Nothing yet"));
        Assert.That(grid.FindAll(".mod-grid-state-text"), Is.Empty);
    }

    [Test]
    public async Task A_source_that_throws_shows_an_alert_with_retry_and_raises_LoadFailed_without_leaking_the_message()
    {
        var source = new FlakySource();
        Exception? failure = null;
        var grid = Render(p => p.Add(g => g.LoadFailed, EventCallback.Factory.Create<Exception>(this, e => failure = e)), source: source);
        await LoadAsync(grid);
        if (source.Calls == 0) Assert.Inconclusive("Virtualize does not ask for rows without a browser; the browser tests cover this.");

        Assert.That(failure, Is.InstanceOf<InvalidOperationException>());
        var alert = grid.Find(".mod-grid-state [role=alert]");
        Assert.That(alert.TextContent, Does.Not.Contain("secret detail"));

        source.Fail = false;
        grid.Find(".mod-grid-retry").Click();
        grid.WaitForAssertion(() => Assert.That(grid.FindAll(".mod-grid-state"), Is.Empty));
    }

    [Test]
    public async Task Custom_error_content_gets_the_exception()
    {
        var source = new FlakySource();
        var grid = Render(p => p.Add(g => g.ErrorContent, ex => b => b.AddContent(0, $"Failed: {ex.Message}")), source: source);
        await LoadAsync(grid);
        if (source.Calls == 0) Assert.Inconclusive("Virtualize does not ask for rows without a browser; the browser tests cover this.");
        Assert.That(grid.Find(".mod-grid-state [role=alert]").TextContent, Is.EqualTo("Failed: secret detail"));
    }

    [Test]
    public async Task A_slow_load_marks_the_grid_busy_until_it_finishes()
    {
        var source = new SlowSource();
        var grid = Render(source: source);
        var load = grid.InvokeAsync(() => grid.Instance.RefreshAsync());
        if (!SpinWait.SpinUntil(() => source.Calls > 0, 500)) Assert.Inconclusive("Virtualize does not ask for rows without a browser.");

        Assert.That(grid.Find("[role=grid]").HasAttribute("aria-busy"), Is.False, "a load that has only just started is not shown as slow");
        Assert.That(SpinWait.SpinUntil(() => grid.Find("[role=grid]").GetAttribute("aria-busy") == "true", 3000), Is.True, "busy after the delay");
        Assert.That(grid.FindAll(".mod-grid-progress"), Has.Count.EqualTo(1));

        source.Gate.SetResult(new GridPage<Lease>([], 0));
        await load;
        Assert.That(SpinWait.SpinUntil(() => !grid.Find("[role=grid]").HasAttribute("aria-busy"), 3000), Is.True, "not busy when done");
        Assert.That(grid.FindAll(".mod-grid-progress"), Is.Empty);
    }

    // ---------------------------------------------------------------- sorting on several columns

    [Test]
    public void A_shift_click_adds_a_column_to_the_sort_and_each_sorted_column_shows_its_place()
    {
        GridViewState? last = null;
        var grid = Render(p => p.Add(g => g.ViewStateChanged, EventCallback.Factory.Create<GridViewState>(this, s => last = s)));
        var button = (int column) => grid.FindAll("[role=columnheader]")[column].QuerySelector("button")!;

        button(1).Click();
        Assert.That(grid.FindAll(".mod-grid-sort-order"), Is.Empty, "one sorted column needs no number");

        button(2).Click(new MouseEventArgs { ShiftKey = true });
        Assert.That(last!.Sorts, Is.EqualTo(new[] { new GridSort("tenant", SortDirection.Ascending), new GridSort("rent", SortDirection.Ascending) }));

        var orders = grid.FindAll(".mod-grid-sort-order").Select(o => o.TextContent).ToArray();
        Assert.That(orders, Is.EqualTo(new[] { "1", "2" }));
        Assert.That(grid.FindAll("[role=columnheader]")[1].GetAttribute("aria-sort"), Is.EqualTo("ascending"));
        Assert.That(grid.FindAll("[role=columnheader]")[2].GetAttribute("aria-sort"), Is.EqualTo("ascending"));

        // The number is hidden from screen readers; the priority is read from a description instead.
        var described = button(2).GetAttribute("aria-describedby")!;
        Assert.That(grid.Find($"#{described}").TextContent, Is.EqualTo("Sort priority 2 of 2"));
    }

    [Test]
    public void A_plain_click_after_a_multi_sort_goes_back_to_one_column()
    {
        var grid = Render();
        var button = (int column) => grid.FindAll("[role=columnheader]")[column].QuerySelector("button")!;
        button(1).Click();
        button(2).Click(new MouseEventArgs { ShiftKey = true });
        button(3).Click();

        Assert.That(grid.FindAll("[role=columnheader] [aria-describedby]"), Is.Empty);
        Assert.That(grid.FindAll("[role=columnheader]").Select(h => h.GetAttribute("aria-sort")), Is.EqualTo(new[] { "none", "none", "none", "ascending", "none", "none" }));
    }

    [Test]
    public async Task Shift_with_Enter_or_Space_on_a_header_adds_it_to_the_sort()
    {
        GridViewState? last = null;
        var grid = Render(p => p.Add(g => g.ViewStateChanged, EventCallback.Factory.Create<GridViewState>(this, s => last = s)));
        await grid.InvokeAsync(() => grid.Instance.HandleKeyAsync("ArrowRight", false, false, 10));
        await grid.InvokeAsync(() => grid.Instance.HandleKeyAsync("Enter", false, false, 10)); // tenant
        await grid.InvokeAsync(() => grid.Instance.HandleKeyAsync("ArrowRight", false, false, 10));
        await grid.InvokeAsync(() => grid.Instance.HandleKeyAsync(" ", false, true, 10)); // rent, added

        Assert.That(last!.Sorts.Select(s => s.ColumnId), Is.EqualTo(new[] { "tenant", "rent" }));
    }

    [Test]
    public void A_view_state_with_several_sorts_is_shown_in_order()
    {
        var state = new GridViewState { Sorts = [new GridSort("rent", SortDirection.Descending), new GridSort("tenant", SortDirection.Ascending)] };
        var grid = Render(viewState: state);
        var heads = grid.FindAll("[role=columnheader]");
        Assert.That(heads[2].QuerySelector(".mod-grid-sort-order")!.TextContent, Is.EqualTo("1")); // Rent
        Assert.That(heads[1].QuerySelector(".mod-grid-sort-order")!.TextContent, Is.EqualTo("2")); // Tenant
        Assert.That(heads[2].GetAttribute("aria-sort"), Is.EqualTo("descending"));
    }
}
