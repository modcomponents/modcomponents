using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace ModComponents.DataGrid.BrowserTests;

/// <summary>
/// Runs the grid in real browsers. Engines come from MODGRID_BROWSERS (default chromium; the full run is
/// "chromium,firefox,webkit"). MODGRID_CHROMIUM_CHANNEL picks an installed browser such as "chrome" or "msedge" for the
/// chromium engine instead of the one Playwright downloads.
/// </summary>
[TestFixtureSource(nameof(Engines))]
public class GridBrowserTests(string engine)
{
    public static IEnumerable<string> Engines =>
        (Environment.GetEnvironmentVariable("MODGRID_BROWSERS") ?? "chromium")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private const string DataRows = ".mod-grid-body [role=row]:not(.mod-grid-placeholder):not(.mod-grid-state)";

    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;
    private IBrowserContext _context = null!;
    private IPage _page = null!;
    private readonly List<string> _consoleErrors = [];

    [OneTimeSetUp]
    public async Task LaunchAsync()
    {
        _playwright = await Playwright.CreateAsync();
        var type = engine switch
        {
            "chromium" => _playwright.Chromium,
            "firefox" => _playwright.Firefox,
            "webkit" => _playwright.Webkit,
            _ => throw new ArgumentException($"Unknown engine '{engine}'.")
        };

        var channel = engine == "chromium" ? Environment.GetEnvironmentVariable("MODGRID_CHROMIUM_CHANNEL") : null;
        _browser = await type.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true, Channel = string.IsNullOrEmpty(channel) ? null : channel });
    }

    [OneTimeTearDown]
    public async Task CloseAsync()
    {
        await _browser.CloseAsync();
        _playwright.Dispose();
    }

    [TearDown]
    public async Task CloseContextAsync()
    {
        if (_context is not null) await _context.CloseAsync();
    }

    private async Task<IPage> OpenAsync(BrowserNewContextOptions? options = null)
    {
        _consoleErrors.Clear();
        _context = await _browser.NewContextAsync(options ?? new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 800 } });
        _page = await _context.NewPageAsync();
        _page.Console += (_, m) =>
        {
            // The dev server probes for a hot reload settings file that a static build does not have.
            if (m.Type == "error" && !m.Text.Contains("404")) _consoleErrors.Add(m.Text);
        };
        _page.PageError += (_, e) => _consoleErrors.Add(e);

        await _page.GotoAsync(SampleServer.BaseUrl);
        await _page.Locator(DataRows).First.WaitForAsync(new LocatorWaitForOptions { Timeout = 90_000 });
        return _page;
    }

    private static string FirstRowCell(int column) => $"{DataRows} >> nth=0 >> [role=gridcell] >> nth={column}";

    private static ILocator Header(IPage page, string title) =>
        page.GetByRole(AriaRole.Columnheader, new PageGetByRoleOptions { Name = title, Exact = true });

    private static async Task<string[]> ColumnTexts(IPage page, int column, int take)
    {
        var texts = await page.Locator($"{DataRows} [role=gridcell]:nth-child({column + 1})").AllTextContentsAsync();
        return texts.Take(take).ToArray();
    }

    private async Task<double> RowHeight(IPage page) =>
        (await page.Locator(DataRows).First.BoundingBoxAsync())!.Height;

    private async Task SettleAsync(IPage page) => await page.WaitForTimeoutAsync(400);

    [Test]
    public async Task The_grid_has_the_structure_a_screen_reader_needs()
    {
        var page = await OpenAsync();
        var grid = page.GetByRole(AriaRole.Grid, new PageGetByRoleOptions { Name = "Leases" });

        Assert.That(await grid.GetAttributeAsync("aria-rowcount"), Is.EqualTo("5001")); // 5,000 rows and the header
        Assert.That(await grid.GetAttributeAsync("aria-colcount"), Is.EqualTo("13"));
        Assert.That(await grid.GetAttributeAsync("tabindex"), Is.EqualTo("0"));
        Assert.That(await grid.Locator("> [role=rowgroup]").CountAsync(), Is.EqualTo(2));
        Assert.That(await grid.Locator("[role=columnheader]").CountAsync(), Is.EqualTo(13));
        Assert.That(await page.Locator("[role=row]").First.GetAttributeAsync("aria-rowindex"), Is.EqualTo("1"));
        Assert.That(await page.Locator(DataRows).First.GetAttributeAsync("aria-rowindex"), Is.EqualTo("2"));
        Assert.That(await page.Locator(DataRows).First.Locator("[role=gridcell]").First.GetAttributeAsync("aria-colindex"), Is.EqualTo("1"));
        Assert.That(_consoleErrors, Is.Empty);
    }

    [Test]
    public async Task Only_the_rows_in_view_are_in_the_page_and_the_rest_arrive_on_scroll()
    {
        var page = await OpenAsync();
        Assert.That(await page.Locator(DataRows).CountAsync(), Is.LessThan(100));

        await page.Locator(".mod-grid").EvaluateAsync("g => g.scrollTop = g.scrollHeight");
        await SettleAsync(page);

        Assert.That(await page.Locator(".mod-grid-placeholder").CountAsync(), Is.EqualTo(0));
        var last = page.Locator(DataRows).Last;
        Assert.That(await last.GetAttributeAsync("aria-rowindex"), Is.EqualTo("5001"));
        Assert.That(await page.Locator(DataRows).CountAsync(), Is.LessThan(100));
        Assert.That(_consoleErrors, Is.Empty);
    }

    // The in-memory source answers at once. If that answer beats Virtualize's first measurement of the empty grid, it
    // asks for the end of the list, shows it for a moment and only then comes back to the top. The observer sees every
    // row that is ever put in the page, however briefly.
    [TestCase(false)]
    [TestCase(true)]
    public async Task The_first_load_never_shows_rows_from_the_end_of_the_list(bool touch)
    {
        _context = await _browser.NewContextAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 800 }, HasTouch = touch, IsMobile = touch && engine != "firefox" });
        var page = await _context.NewPageAsync();
        await page.AddInitScriptAsync("""
            window.__highestRow = 0;
            new MutationObserver(() => {
                for (const row of document.querySelectorAll('.mod-grid-body [aria-rowindex]'))
                    window.__highestRow = Math.max(window.__highestRow, Number(row.getAttribute('aria-rowindex')));
            }).observe(document, { subtree: true, childList: true, attributes: true, attributeFilter: ['aria-rowindex'] });
            """);

        await page.GotoAsync(SampleServer.BaseUrl);
        await page.Locator(DataRows).First.WaitForAsync(new LocatorWaitForOptions { Timeout = 90_000 });
        await SettleAsync(page);

        Assert.That(await page.EvaluateAsync<int>("window.__highestRow"), Is.InRange(2, 200)); // a screenful and overscan
    }

    [Test]
    public async Task Clicking_a_header_cycles_ascending_descending_none()
    {
        var page = await OpenAsync();
        var tenant = Header(page, "Tenant");
        var button = tenant.GetByRole(AriaRole.Button);

        await button.ClickAsync();
        await SettleAsync(page);
        Assert.That(await tenant.GetAttributeAsync("aria-sort"), Is.EqualTo("ascending"));
        var asc = await ColumnTexts(page, 1, 25);
        Assert.That(asc, Is.EqualTo(asc.OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToArray()));

        await button.ClickAsync();
        await SettleAsync(page);
        Assert.That(await tenant.GetAttributeAsync("aria-sort"), Is.EqualTo("descending"));
        var desc = await ColumnTexts(page, 1, 25);
        Assert.That(desc, Is.EqualTo(desc.OrderByDescending(t => t, StringComparer.OrdinalIgnoreCase).ToArray()));

        await button.ClickAsync();
        await SettleAsync(page);
        Assert.That(await tenant.GetAttributeAsync("aria-sort"), Is.EqualTo("none"));
        Assert.That(await ColumnTexts(page, 0, 5), Is.EqualTo(new[] { "1", "2", "3", "4", "5" })); // back to source order
    }

    private static async Task AssertOrderedByStateThenTenantAsync(IPage page)
    {
        var states = await ColumnTexts(page, 3, 40);
        var tenants = await ColumnTexts(page, 1, 40);
        var pairs = states.Zip(tenants).ToArray();
        Assert.That(pairs, Is.EqualTo(pairs.OrderBy(p => p.First, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Second, StringComparer.OrdinalIgnoreCase).ToArray()));
        Assert.That(states.Distinct().Count(), Is.LessThan(states.Length), "the sample has repeated states, so the second sort matters");
    }

    [Test]
    public async Task Shift_click_sorts_by_several_columns_in_the_order_they_were_added()
    {
        var page = await OpenAsync();
        await Header(page, "State").GetByRole(AriaRole.Button).ClickAsync();
        await Header(page, "Tenant").GetByRole(AriaRole.Button).ClickAsync(new LocatorClickOptions { Modifiers = [KeyboardModifier.Shift] });
        await SettleAsync(page);

        await AssertOrderedByStateThenTenantAsync(page);
        Assert.That(await Header(page, "State").Locator(".mod-grid-sort-order").TextContentAsync(), Is.EqualTo("1"));
        Assert.That(await Header(page, "Tenant").Locator(".mod-grid-sort-order").TextContentAsync(), Is.EqualTo("2"));
        Assert.That(await Header(page, "State").GetAttributeAsync("aria-sort"), Is.EqualTo("ascending"));
        Assert.That(await Header(page, "Tenant").GetAttributeAsync("aria-sort"), Is.EqualTo("ascending"));
        Assert.That(await page.Locator(".status").TextContentAsync(), Does.Contain("sort: state Ascending, tenant Ascending"));

        // Shift-click again flips Tenant to descending in place; a plain click returns to one column.
        await Header(page, "Tenant").GetByRole(AriaRole.Button).ClickAsync(new LocatorClickOptions { Modifiers = [KeyboardModifier.Shift] });
        await SettleAsync(page);
        Assert.That(await Header(page, "Tenant").GetAttributeAsync("aria-sort"), Is.EqualTo("descending"));
        Assert.That(await Header(page, "Tenant").Locator(".mod-grid-sort-order").TextContentAsync(), Is.EqualTo("2"));

        await Header(page, "Type").GetByRole(AriaRole.Button).ClickAsync();
        await SettleAsync(page);
        Assert.That(await page.Locator(".mod-grid-sort-order").CountAsync(), Is.EqualTo(0));
        Assert.That(await Header(page, "State").GetAttributeAsync("aria-sort"), Is.EqualTo("none"));
    }

    [Test]
    public async Task Shift_with_Enter_sorts_by_several_columns_from_the_keyboard()
    {
        var page = await OpenAsync();
        await TabIntoGridAsync(page);
        await PressAsync(page, "ArrowRight", 3); // State
        await PressAsync(page, "Enter");
        await PressAsync(page, "ArrowLeft", 2); // Tenant
        await PressAsync(page, "Shift+Enter");
        await SettleAsync(page);

        await AssertOrderedByStateThenTenantAsync(page);
        Assert.That(await Header(page, "Tenant").Locator(".mod-grid-sort-order").TextContentAsync(), Is.EqualTo("2"));
        await Expect(page.Locator(Grid)).ToBeFocusedAsync();
    }

    [Test]
    public async Task Sorting_by_numbers_orders_by_value_and_keeps_the_scroll_window_valid()
    {
        var page = await OpenAsync();
        await Header(page, "Sq ft").GetByRole(AriaRole.Button).ClickAsync();
        await SettleAsync(page);
        var values = (await ColumnTexts(page, 5, 25)).Select(t => int.Parse(t.Replace(",", ""))).ToArray();
        Assert.That(values, Is.Ordered);
        Assert.That(values[0], Is.LessThan(1000));
    }

    private const string Grid = ".mod-grid";

    // Tab from the last control above the grid, so the browser treats the focus as keyboard focus.
    private static async Task TabIntoGridAsync(IPage page)
    {
        await page.Locator("#hide-columns").FocusAsync();
        await page.Keyboard.PressAsync("Tab");
        await Expect(page.Locator(Grid)).ToBeFocusedAsync();
    }

    private static async Task<string?> ActiveIdAsync(IPage page) => await page.Locator(Grid).GetAttributeAsync("aria-activedescendant");

    private static ILocator ActiveCell(IPage page) => page.Locator($"{Grid} [data-active]");

    private static async Task PressAsync(IPage page, string key, int times = 1)
    {
        for (var i = 0; i < times; i++) await page.Keyboard.PressAsync(key);
        await page.WaitForTimeoutAsync(250); // each key is a round trip to .NET and a render
    }

    [Test]
    public async Task A_header_can_be_sorted_from_the_keyboard()
    {
        var page = await OpenAsync();
        var tenant = Header(page, "Tenant");

        await TabIntoGridAsync(page);
        await PressAsync(page, "ArrowRight");
        await PressAsync(page, "Enter");
        Assert.That(await tenant.GetAttributeAsync("aria-sort"), Is.EqualTo("ascending"));

        await PressAsync(page, "Space");
        Assert.That(await tenant.GetAttributeAsync("aria-sort"), Is.EqualTo("descending"));

        // Sorting must not drop the user's place: the grid keeps the focus and the same header stays active.
        await Expect(page.Locator(Grid)).ToBeFocusedAsync();
        Assert.That(await ActiveCell(page).GetAttributeAsync("id"), Is.EqualTo(await tenant.GetAttributeAsync("id")));
    }

    [Test]
    public async Task The_grid_is_one_tab_stop_and_shows_the_active_cell_with_a_focus_ring()
    {
        var page = await OpenAsync();
        Assert.That(await page.Locator($"{Grid} button[tabindex='-1']").CountAsync(), Is.EqualTo(12)); // every sort button but "Notes"

        await TabIntoGridAsync(page);
        Assert.That(await ActiveCell(page).GetAttributeAsync("role"), Is.EqualTo("columnheader"));
        Assert.That(await ActiveIdAsync(page), Is.EqualTo(await ActiveCell(page).GetAttributeAsync("id")));
        Assert.That(await ActiveCell(page).EvaluateAsync<string>("c => getComputedStyle(c).outlineStyle"), Is.EqualTo("solid"));
        Assert.That(await page.Locator(Grid).EvaluateAsync<string>("g => getComputedStyle(g).outlineStyle"), Is.EqualTo("none"));

        await page.Keyboard.PressAsync("Tab"); // leaves the grid, not into the next header
        Assert.That(await page.EvaluateAsync<bool>("document.activeElement.closest('.mod-grid') === null"), Is.True);
    }

    [Test]
    public async Task Arrow_keys_move_between_cells_and_scroll_them_into_view()
    {
        var page = await OpenAsync();
        await TabIntoGridAsync(page);

        await PressAsync(page, "ArrowDown", 3);
        var cell = ActiveCell(page);
        Assert.That(await cell.GetAttributeAsync("role"), Is.EqualTo("gridcell"));
        Assert.That(await cell.Locator("xpath=..").GetAttributeAsync("aria-rowindex"), Is.EqualTo("4")); // header, then data rows 0 to 2
        Assert.That(await cell.GetAttributeAsync("aria-colindex"), Is.EqualTo("1"));

        await PressAsync(page, "ArrowRight", 2);
        Assert.That(await ActiveCell(page).GetAttributeAsync("aria-colindex"), Is.EqualTo("3"));
        await PressAsync(page, "ArrowUp", 3);
        Assert.That(await ActiveCell(page).GetAttributeAsync("role"), Is.EqualTo("columnheader"));

        // Ctrl+End reaches the last cell of 5,000 rows, which has to be scrolled to and be in view both ways.
        await PressAsync(page, "Control+End");
        await page.WaitForTimeoutAsync(400);
        var active = ActiveCell(page);
        Assert.That(await active.Locator("xpath=..").GetAttributeAsync("aria-rowindex"), Is.EqualTo("5001"));
        Assert.That(await active.GetAttributeAsync("aria-colindex"), Is.EqualTo("13"));
        Assert.That(await ActiveIdAsync(page), Is.EqualTo(await active.GetAttributeAsync("id")));

        var grid = (await page.Locator(Grid).BoundingBoxAsync())!;
        var box = (await active.BoundingBoxAsync())!;
        Assert.That(box.X, Is.GreaterThanOrEqualTo(grid.X - 1));
        Assert.That(box.X + box.Width, Is.LessThanOrEqualTo(grid.X + grid.Width + 1));
        Assert.That(box.Y, Is.GreaterThanOrEqualTo(grid.Y - 1));
        Assert.That(box.Y + box.Height, Is.LessThanOrEqualTo(grid.Y + grid.Height + 1));

        await PressAsync(page, "Control+Home");
        await page.WaitForTimeoutAsync(400);
        Assert.That(await ActiveCell(page).GetAttributeAsync("role"), Is.EqualTo("columnheader"));
        Assert.That(await page.Locator(Grid).EvaluateAsync<double>("g => g.scrollTop"), Is.EqualTo(0).Within(1));
        Assert.That(_consoleErrors, Is.Empty);
    }

    [Test]
    public async Task Page_keys_move_a_screenful_and_Home_and_End_move_along_the_row()
    {
        var page = await OpenAsync();
        await TabIntoGridAsync(page);
        await PressAsync(page, "ArrowDown");
        await PressAsync(page, "PageDown");
        await page.WaitForTimeoutAsync(300);

        var rowIndex = int.Parse((await ActiveCell(page).Locator("xpath=..").GetAttributeAsync("aria-rowindex"))!);
        Assert.That(rowIndex, Is.InRange(10, 30)); // a 30rem grid shows about 14 rows at 32 px
        Assert.That(await page.Locator(Grid).EvaluateAsync<double>("g => g.scrollTop"), Is.GreaterThan(0));

        await PressAsync(page, "End");
        Assert.That(await ActiveCell(page).GetAttributeAsync("aria-colindex"), Is.EqualTo("13"));
        await PressAsync(page, "Home");
        Assert.That(await ActiveCell(page).GetAttributeAsync("aria-colindex"), Is.EqualTo("1"));
        await PressAsync(page, "PageUp");
        await page.WaitForTimeoutAsync(300);
        Assert.That(int.Parse((await ActiveCell(page).Locator("xpath=..").GetAttributeAsync("aria-rowindex"))!), Is.LessThan(rowIndex));
    }

    [Test]
    public async Task Space_selects_the_active_row_and_does_not_scroll_the_page()
    {
        var page = await OpenAsync();
        await TabIntoGridAsync(page);
        await PressAsync(page, "ArrowDown", 2);
        var row = ActiveCell(page).Locator("xpath=..");

        await PressAsync(page, "Space");
        Assert.That(await row.GetAttributeAsync("aria-selected"), Is.EqualTo("true"));
        Assert.That(await page.Locator(".status").TextContentAsync(), Does.Contain("selected: 1"));
        Assert.That(await page.EvaluateAsync<double>("document.scrollingElement.scrollTop"), Is.EqualTo(0));

        await PressAsync(page, "Space");
        Assert.That(await row.GetAttributeAsync("aria-selected"), Is.EqualTo("false"));
    }

    [Test]
    public async Task A_click_moves_the_active_cell_without_showing_a_focus_ring_and_the_keyboard_continues_from_there()
    {
        var page = await OpenAsync();
        var cell = page.Locator(DataRows).Nth(4).Locator("[role=gridcell]").Nth(2);
        await cell.ClickAsync();
        await page.WaitForTimeoutAsync(250);

        Assert.That(await ActiveCell(page).GetAttributeAsync("id"), Is.EqualTo(await cell.GetAttributeAsync("id")));
        Assert.That(await page.Locator(Grid).GetAttributeAsync("data-kbd"), Is.Null);
        Assert.That(await ActiveCell(page).EvaluateAsync<string>("c => getComputedStyle(c).outlineStyle"), Is.EqualTo("none"));
        await Expect(page.Locator(Grid)).ToBeFocusedAsync();

        await PressAsync(page, "ArrowRight");
        Assert.That(await ActiveCell(page).GetAttributeAsync("aria-colindex"), Is.EqualTo("4"));
        Assert.That(await ActiveCell(page).EvaluateAsync<string>("c => getComputedStyle(c).outlineStyle"), Is.EqualTo("solid"));
    }

    [Test]
    public async Task Clicking_a_header_button_leaves_the_focus_on_the_grid()
    {
        var page = await OpenAsync();
        await Header(page, "Tenant").GetByRole(AriaRole.Button).ClickAsync();
        await page.WaitForTimeoutAsync(300);
        await Expect(page.Locator(Grid)).ToBeFocusedAsync();
        Assert.That(await ActiveCell(page).GetAttributeAsync("id"), Is.EqualTo(await Header(page, "Tenant").GetAttributeAsync("id")));
    }

    // ---------------------------------------------------------------- empty, failed, loading

    [Test]
    public async Task A_source_with_no_rows_shows_the_empty_state_under_the_header()
    {
        var page = await OpenAsync();
        await page.SelectOptionAsync("#scenario", "Empty");
        await Expect(page.Locator(".mod-grid-state [role=status]")).ToContainTextAsync("No rows to show.");

        Assert.That(await page.Locator(Grid).GetAttributeAsync("aria-rowcount"), Is.EqualTo("1"));
        Assert.That(await page.Locator("[role=columnheader]").CountAsync(), Is.EqualTo(13));
        Assert.That(await page.Locator(DataRows).CountAsync(), Is.EqualTo(0));

        await page.SelectOptionAsync("#scenario", "Normal");
        await Expect(page.Locator(".mod-grid-state")).ToHaveCountAsync(0);
        await Expect(page.Locator(DataRows).First).ToBeVisibleAsync();
    }

    [Test]
    public async Task A_failing_source_shows_an_alert_with_a_retry_button_and_not_the_exception_message()
    {
        var page = await OpenAsync();
        await page.SelectOptionAsync("#scenario", "Failing");
        var alert = page.Locator(".mod-grid-state [role=alert]");
        await Expect(alert).ToContainTextAsync("Rows could not be loaded.");
        Assert.That(await alert.TextContentAsync(), Does.Not.Contain("sample's data source")); // the message stays out of the page
        Assert.That(await page.Locator("[role=columnheader]").CountAsync(), Is.EqualTo(13));
        Assert.That(await page.Locator(".mod-grid-retry").CountAsync(), Is.EqualTo(1));
        Assert.That(await page.Locator(".status").TextContentAsync(), Does.Contain("load failed: 1")); // LoadFailed was raised
    }

    [Test]
    public async Task Try_again_reloads_the_rows_once_the_source_works()
    {
        var page = await OpenAsync();
        await page.SelectOptionAsync("#scenario", "Failing");
        await Expect(page.Locator(".mod-grid-retry")).ToBeVisibleAsync();

        // The button fixes the sample's source without refreshing the grid, so only Try again can reload it.
        await page.Locator("#fix-source").ClickAsync();
        await page.WaitForTimeoutAsync(300);
        Assert.That(await page.Locator(".mod-grid-state").CountAsync(), Is.EqualTo(1), "the grid does not reload by itself");

        await page.Locator(".mod-grid-retry").ClickAsync();
        await Expect(page.Locator(DataRows).First).ToBeVisibleAsync();
        await Expect(page.Locator(".mod-grid-state")).ToHaveCountAsync(0);
        Assert.That(await page.Locator(Grid).GetAttributeAsync("aria-rowcount"), Is.EqualTo("5001"));
    }

    [Test]
    public async Task A_slow_source_shows_busy_and_a_progress_bar_until_the_rows_arrive()
    {
        var page = await OpenAsync();
        await page.SelectOptionAsync("#scenario", "Slow");
        await Expect(page.Locator(Grid)).ToHaveAttributeAsync("aria-busy", "true");
        await Expect(page.Locator(".mod-grid-progress")).ToHaveCountAsync(1);

        await Expect(page.Locator(Grid)).Not.ToHaveAttributeAsync("aria-busy", "true", new() { Timeout = 10_000 });
        await Expect(page.Locator(".mod-grid-progress")).ToHaveCountAsync(0);
        await Expect(page.Locator(DataRows).First).ToBeVisibleAsync();
    }

    [TestCase("Empty")]
    [TestCase("Failing")]
    public async Task The_empty_and_failed_states_pass_axe(string scenario)
    {
        var page = await OpenAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 800 }, ReducedMotion = ReducedMotion.Reduce });
        await page.SelectOptionAsync("#scenario", scenario);
        await Expect(page.Locator(".mod-grid-state")).ToHaveCountAsync(1);
        await SettleAsync(page);

        var axe = await page.Locator(Grid).RunAxe(
            new AxeRunOptions { RunOnly = new RunOnlyOptions { Type = "tag", Values = ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"] } });
        Assert.That(axe.Violations, Is.Empty, string.Join("\n", axe.Violations.Select(v => $"{v.Id}: {v.Help} ({v.Nodes.Length} nodes) {v.Nodes.FirstOrDefault()?.Html}")));
    }

    [Test]
    public async Task The_header_stays_put_and_lines_up_with_the_cells_when_the_grid_scrolls()
    {
        var page = await OpenAsync();
        await page.Locator(".mod-grid").EvaluateAsync("g => { g.scrollTop = 4000; g.scrollLeft = 220; }");
        await SettleAsync(page);

        var grid = await page.Locator(".mod-grid").BoundingBoxAsync();
        var head = await page.Locator(".mod-grid-head").BoundingBoxAsync();
        Assert.That(head!.Y, Is.EqualTo(grid!.Y).Within(3)); // inside the border

        var headerCell = await Header(page, "Tenant").BoundingBoxAsync();
        var cell = await page.Locator(DataRows).First.Locator("[role=gridcell]").Nth(1).BoundingBoxAsync();
        Assert.That(headerCell!.X, Is.EqualTo(cell!.X).Within(1));
        Assert.That(headerCell.Width, Is.EqualTo(cell.Width).Within(1));
    }

    [Test]
    public async Task Selection_toggles_on_click_and_is_marked_in_two_ways()
    {
        var page = await OpenAsync();
        var row = page.Locator(DataRows).Nth(2);

        await row.ClickAsync();
        Assert.That(await row.GetAttributeAsync("aria-selected"), Is.EqualTo("true"));
        Assert.That(await row.GetAttributeAsync("data-selected"), Is.EqualTo("true"));
        Assert.That(await page.Locator(".status").TextContentAsync(), Does.Contain("selected: 1"));

        await row.ClickAsync();
        Assert.That(await row.GetAttributeAsync("aria-selected"), Is.EqualTo("false"));
    }

    [Test]
    public async Task Density_sets_the_row_height_the_virtualizer_uses()
    {
        var page = await OpenAsync();
        Assert.That(await RowHeight(page), Is.EqualTo(32).Within(0.01));

        await page.SelectOptionAsync("#density", "Compact");
        await SettleAsync(page);
        Assert.That(await RowHeight(page), Is.EqualTo(28).Within(0.01));
        // The scroll height is what Virtualize computed from its row height: 5,000 rows plus the header.
        Assert.That(await page.Locator(".mod-grid").EvaluateAsync<double>("g => g.scrollHeight"), Is.EqualTo(5000 * 28 + 28).Within(2));

        await page.SelectOptionAsync("#density", "Comfortable");
        await SettleAsync(page);
        Assert.That(await RowHeight(page), Is.EqualTo(40).Within(0.01));
        Assert.That(await page.Locator(".mod-grid").EvaluateAsync<double>("g => g.scrollHeight"), Is.EqualTo(5000 * 40 + 40).Within(2));
    }

    [Test]
    public async Task The_view_state_can_pick_and_order_columns()
    {
        var page = await OpenAsync();
        await page.CheckAsync("#hide-columns");
        await SettleAsync(page);

        var titles = (await page.Locator("[role=columnheader]").AllTextContentsAsync()).Select(t => t.Trim()).ToArray();
        Assert.That(titles, Is.EqualTo(new[] { "Tenant", "State", "Monthly rent", "Active" }));
        Assert.That(await page.Locator(".mod-grid").GetAttributeAsync("aria-colcount"), Is.EqualTo("4"));
    }

    [Test]
    public async Task Fifty_thousand_rows_sort_in_a_second_or_so()
    {
        var page = await OpenAsync();
        await page.SelectOptionAsync("#row-count", "50000");
        await Expect(page.Locator(".mod-grid")).ToHaveAttributeAsync("aria-rowcount", "50001");

        var watch = System.Diagnostics.Stopwatch.StartNew();
        await Header(page, "Tenant").GetByRole(AriaRole.Button).ClickAsync();
        await Expect(Header(page, "Tenant")).ToHaveAttributeAsync("aria-sort", "ascending");
        await Expect(page.Locator(DataRows).First.Locator("[role=gridcell]").Nth(1)).ToHaveTextAsync("American Tower");
        watch.Stop();

        TestContext.Out.WriteLine($"[{engine}] sort 50,000 rows to the first visible window: {watch.ElapsedMilliseconds} ms");
        Assert.That(watch.ElapsedMilliseconds, Is.LessThan(5000)); // a smoke check on the debug build, not the 300 ms target
    }

    [Test]
    public async Task A_phone_gets_44px_rows_and_taps_select_without_the_page_scrolling_sideways()
    {
        var options = new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 390, Height = 844 }, HasTouch = true };
        if (engine != "firefox") options.IsMobile = true; // Firefox does not support mobile emulation
        var page = await OpenAsync(options);

        var coarse = await page.EvaluateAsync<bool>("matchMedia('(pointer: coarse)').matches");
        if (!coarse) Assert.Inconclusive($"{engine} does not report a coarse pointer under emulation here.");

        Assert.That(await RowHeight(page), Is.EqualTo(44).Within(0.01));
        Assert.That(await page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= innerWidth"), Is.True);

        var row = page.Locator(DataRows).Nth(3);
        await row.TapAsync();
        Assert.That(await row.GetAttributeAsync("aria-selected"), Is.EqualTo("true"));
    }

    [Test]
    public async Task Taps_select_with_touch_emulation_on_a_desktop_sized_screen()
    {
        var options = new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 800 }, HasTouch = true };
        var page = await OpenAsync(options);
        var row = page.Locator(DataRows).Nth(1);
        await row.TapAsync();
        Assert.That(await row.GetAttributeAsync("aria-selected"), Is.EqualTo("true"));

        await Header(page, "Tenant").GetByRole(AriaRole.Button).TapAsync();
        await SettleAsync(page);
        Assert.That(await Header(page, "Tenant").GetAttributeAsync("aria-sort"), Is.EqualTo("ascending"));
    }

    [TestCase(ColorScheme.Light)]
    [TestCase(ColorScheme.Dark)]
    public async Task The_grid_passes_axe_and_its_color_pairs_meet_contrast(ColorScheme scheme)
    {
        var page = await OpenAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 800 }, ColorScheme = scheme, ReducedMotion = ReducedMotion.Reduce });
        await Header(page, "Tenant").GetByRole(AriaRole.Button).ClickAsync(); // a sorted header, to check its icon color
        await Header(page, "State").GetByRole(AriaRole.Button).ClickAsync(new LocatorClickOptions { Modifiers = [KeyboardModifier.Shift] }); // a second sort, which shows the order numbers
        await page.Locator(DataRows).Nth(2).ClickAsync(); // a selected row
        await SettleAsync(page);

        var axe = await page.Locator(".mod-grid").RunAxe(
            new AxeRunOptions { RunOnly = new RunOnlyOptions { Type = "tag", Values = ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa"] } });
        Assert.That(axe.Violations, Is.Empty, string.Join("\n", axe.Violations.Select(v => $"{v.Id}: {v.Help} ({v.Nodes.Length} nodes) {v.Nodes.FirstOrDefault()?.Html}")));

        var colors = await page.EvaluateAsync<Dictionary<string, string>>(@"() => {
            const css = (el, p) => getComputedStyle(el)[p];
            const g = document.querySelector('.mod-grid');
            const plain = [...g.querySelectorAll('.mod-grid-body .mod-grid-row')].find(r => !r.dataset.selected && !r.classList.contains('mod-grid-placeholder'));
            const selected = g.querySelector('.mod-grid-row[data-selected]');
            const head = g.querySelector('.mod-grid-colhead');
            const sortedIcon = g.querySelector('.mod-grid-sort[data-sorted] .mod-grid-sort-icon');
            return {
                cellText: css(plain.querySelector('.mod-grid-cell'), 'color'), rowBg: css(plain, 'backgroundColor'),
                selText: css(selected.querySelector('.mod-grid-cell'), 'color'), selBg: css(selected, 'backgroundColor'),
                headText: css(head, 'color'), headBg: css(head, 'backgroundColor'),
                icon: css(sortedIcon, 'color'), order: css(g.querySelector('.mod-grid-sort-order'), 'color'), focus: getComputedStyle(g).getPropertyValue('--mod-color-accent'),
                surface: css(g, 'backgroundColor'), border: css(plain, 'borderBottomColor')
            };
        }");

        double Ratio(string fg, string bg) => Contrast.Ratio(fg, bg);
        TestContext.Out.WriteLine($"[{engine} {scheme}] " + string.Join(", ", colors.Select(c => $"{c.Key}={c.Value}")));
        Assert.Multiple(() =>
        {
            Assert.That(Ratio(colors["cellText"], colors["rowBg"]), Is.GreaterThanOrEqualTo(4.5), "cell text on the row");
            Assert.That(Ratio(colors["selText"], colors["selBg"]), Is.GreaterThanOrEqualTo(4.5), "text on a selected row");
            Assert.That(Ratio(colors["headText"], colors["headBg"]), Is.GreaterThanOrEqualTo(4.5), "header text on the header");
            Assert.That(Ratio(colors["icon"], colors["headBg"]), Is.GreaterThanOrEqualTo(3), "the sorted icon on the header");
            Assert.That(Ratio(colors["order"], colors["headBg"]), Is.GreaterThanOrEqualTo(4.5), "the sort order number on the header");
        });
    }

    [Test]
    public async Task Forced_colors_keep_selection_visible_without_color_fills()
    {
        if (engine != "chromium") Assert.Inconclusive("Forced colors emulation is available in Chromium.");
        var page = await OpenAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 800 }, ForcedColors = ForcedColors.Active });
        var row = page.Locator(DataRows).Nth(2);
        await row.ClickAsync();
        await SettleAsync(page);

        var outline = await row.EvaluateAsync<string>("r => getComputedStyle(r).outlineStyle");
        Assert.That(outline, Is.EqualTo("solid"));
        Assert.That(await page.EvaluateAsync<bool>("matchMedia('(forced-colors: active)').matches"), Is.True);
    }

    [Test]
    public async Task Reduced_motion_turns_transitions_off()
    {
        var page = await OpenAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 800 }, ReducedMotion = ReducedMotion.Reduce });
        var duration = await page.Locator(DataRows).First.EvaluateAsync<string>("r => getComputedStyle(r).transitionDuration");
        Assert.That(duration, Is.EqualTo("0s"));
    }

    [Test]
    public async Task A_theme_attribute_on_an_ancestor_beats_the_system_setting()
    {
        var page = await OpenAsync(new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = 1280, Height = 800 }, ColorScheme = ColorScheme.Dark, ReducedMotion = ReducedMotion.Reduce });
        await page.SelectOptionAsync("#theme", "light");
        await SettleAsync(page);
        Assert.That(await page.Locator(DataRows).First.EvaluateAsync<string>("r => getComputedStyle(r).backgroundColor"), Is.EqualTo("rgb(255, 255, 255)"));

        await page.SelectOptionAsync("#theme", "dark");
        await SettleAsync(page);
        Assert.That(await page.Locator(DataRows).First.EvaluateAsync<string>("r => getComputedStyle(r).backgroundColor"), Is.EqualTo("rgb(41, 41, 41)"));
    }

    [Test]
    public async Task Rows_grow_with_the_root_font_size_and_the_scroll_height_follows()
    {
        // A larger default text size in the browser's settings is a larger root font size. Rows are in rem, the probe
        // reports the new height, and Virtualize recomputes its spacer from it.
        var page = await OpenAsync();
        Assert.That(await RowHeight(page), Is.EqualTo(32).Within(0.01));

        await page.EvaluateAsync("document.documentElement.style.fontSize = '24px'");
        await SettleAsync(page);
        var h = await RowHeight(page);
        Assert.That(h, Is.EqualTo(48).Within(0.01));
        Assert.That(await page.Locator(Grid).EvaluateAsync<double>("g => g.scrollHeight"), Is.EqualTo(5000 * h + h).Within(2));
        Assert.That(await page.Locator(DataRows).First.Locator("[role=gridcell]").Nth(1).EvaluateAsync<double>("c => parseFloat(getComputedStyle(c).fontSize)"), Is.EqualTo(21).Within(0.01));
    }

    private static ILocatorAssertions Expect(ILocator locator) => Assertions.Expect(locator);
}

internal static class LocatorAssertionExtensions
{
    public static Task ToHaveAttributeAsync(this ILocatorAssertions a, string name, string value) => a.ToHaveAttributeAsync(name, value, new LocatorAssertionsToHaveAttributeOptions { Timeout = 60_000 });
    public static Task ToHaveTextAsync(this ILocatorAssertions a, string text) => a.ToHaveTextAsync(text, new LocatorAssertionsToHaveTextOptions { Timeout = 60_000 });
}
