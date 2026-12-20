using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.Virtualization;
using Microsoft.JSInterop;
using ModComponents.DataGrid.Internal;

namespace ModComponents.DataGrid;

/// <summary>
/// A virtualized data grid. It renders only the rows in view, takes rows from an <see cref="IGridDataSource{TItem}"/>
/// a window at a time, and keeps what the user set up in a <see cref="GridViewState"/>.
/// </summary>
/// <typeparam name="TItem">The row type.</typeparam>
/// <typeparam name="TKey">The type of the row key, which identifies a row across refreshes.</typeparam>
public partial class ModDataGrid<TItem, TKey> : IAsyncDisposable where TKey : notnull
{
    private const string ModulePath = "./_content/ModComponents.DataGrid/mod-datagrid.js";

    [Inject] private IJSRuntime JS { get; set; } = default!;

    private ElementReference _root;
    private ElementReference _probe;
    private Virtualize<GridRow<TItem>>? _virtualize;
    private readonly ItemsProviderDelegate<GridRow<TItem>> _provider;

    private GridViewState _state = GridViewState.Empty;
    private GridViewState? _viewStateSeen;
    private object? _dataSourceSeen;
    private IReadOnlyList<GridColumnDefinition<TItem>> _visible = [];
    private double _totalWidth;
    private double _rowHeight;
    private double _loadedRowHeight; // the row height of the Virtualize that rows were last loaded for
    private bool _coarse;
    private int? _totalCount;
    private bool _refreshPending;
    private bool _rendered;
    private readonly HashSet<TKey> _selected = [];
    private IReadOnlyDictionary<string, object>? _virtualizeAttributes = null;

    // Keyboard: the grid is one tab stop and keeps the active cell itself, announced with aria-activedescendant.
    private static int s_nextId;
    private readonly string _id = "mod-grid-" + Interlocked.Increment(ref s_nextId).ToString(CultureInfo.InvariantCulture);
    private GridCell _active = new(GridCell.HeaderRow, 0);
    private bool _revealPending;
    private int _revealPageRows; // rows a PageUp or PageDown moved, which the view scrolls by too

    // The window the data source last returned, which is what Virtualize renders.
    private GridRow<TItem>[] _window = [];
    private int _windowStart;

    // Loading and failure.
    private static readonly TimeSpan LoadingDelay = TimeSpan.FromMilliseconds(150);
    private int _pendingLoads;
    private bool _loading;
    private Exception? _error;
    private bool _disposed;

    private IJSObjectReference? _module;
    private readonly List<double> _watcherIds = [];
    private DotNetObjectReference<GridInteropCallback>? _callback;

    /// <summary>Creates the grid.</summary>
    public ModDataGrid()
    {
        // One delegate for the life of the component, so a parent render does not look like a new data provider.
        _provider = LoadRowsAsync;
    }

    /// <summary>The column definitions. Ids must be unique. Pass a new list instance when the definitions change.</summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<GridColumnDefinition<TItem>> Columns { get; set; } = [];

    /// <summary>Where rows come from.</summary>
    [Parameter, EditorRequired]
    public IGridDataSource<TItem> DataSource { get; set; } = default!;

    /// <summary>Returns the key that identifies a row. It must be unique and stable.</summary>
    [Parameter, EditorRequired]
    public Func<TItem, TKey> KeySelector { get; set; } = default!;

    /// <summary>
    /// The view state: which columns show and how rows are sorted. Bind it with <c>@bind-ViewState</c> to read and
    /// save it, or set it to change the view. Leaving it unbound works too, and the grid then keeps its own.
    /// </summary>
    [Parameter]
    public GridViewState ViewState { get; set; } = GridViewState.Empty;

    /// <summary>Raised when the user changes the view state, for example by sorting a column.</summary>
    [Parameter]
    public EventCallback<GridViewState> ViewStateChanged { get; set; }

    /// <summary>Row height and cell padding. A touch screen always gets at least 44 px rows.</summary>
    [Parameter]
    public GridDensity Density { get; set; } = GridDensity.Default;

    /// <summary>The icon style of the sort indicator.</summary>
    [Parameter]
    public GridSortIconStyle SortIcon { get; set; } = GridSortIconStyle.Arrow;

    /// <summary>
    /// Lets a click or tap on a row select it, and a second one deselect it. From the keyboard, Space on the active
    /// row does the same.
    /// </summary>
    [Parameter]
    public bool Selectable { get; set; }

    /// <summary>Raised when the selection changes, with the keys of the selected rows.</summary>
    [Parameter]
    public EventCallback<IReadOnlyCollection<TKey>> SelectionChanged { get; set; }

    /// <summary>The accessible name of the grid. Give every grid one.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>
    /// How many rows to render beyond the viewport. Defaults to 3, or 10 on a touch screen so a quick flick shows rows
    /// and not blanks.
    /// </summary>
    [Parameter]
    public int? OverscanCount { get; set; }

    /// <summary>What to show when the data source has no rows. Defaults to a short sentence.</summary>
    [Parameter]
    public RenderFragment? EmptyContent { get; set; }

    /// <summary>
    /// What to show when the data source throws. It gets the exception. Defaults to a short sentence and a retry button.
    /// A custom one can call <see cref="RefreshAsync"/> to retry. The exception message is not shown by default.
    /// </summary>
    [Parameter]
    public RenderFragment<Exception>? ErrorContent { get; set; }

    /// <summary>Raised when loading rows fails, for logging. The grid itself then shows <see cref="ErrorContent"/>.</summary>
    [Parameter]
    public EventCallback<Exception> LoadFailed { get; set; }

    /// <summary>Other attributes go on the grid's root element. <c>class</c> and <c>style</c> are added to the grid's own.</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    /// <summary>The keys of the selected rows.</summary>
    public IReadOnlyCollection<TKey> SelectedKeys => _selected;

    /// <summary>
    /// Reloads the rows on screen from the data source. Call it after the source's list changed. Scroll position,
    /// sort order and selection stay.
    /// </summary>
    public async Task RefreshAsync()
    {
        // RefreshDataAsync loads the rows but does not render them, so the grid renders after it. InvokeAsync makes this
        // safe to call from any thread.
        await InvokeAsync(async () =>
        {
            if (_virtualize is null) return;
            _error = null; // a retry starts clean
            await _virtualize.RefreshDataAsync();
            StateHasChanged();
        });
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _rowHeight = DefaultRowHeight(Density);

#if NET11_0_OR_GREATER
        // From .NET 11 Virtualize can tell which rows are the same row across a reload, by key. It is passed as an
        // attribute splat because the parameter does not exist on .NET 9 and 10.
        _virtualizeAttributes = new Dictionary<string, object>
        {
            ["ItemComparer"] = new GridRowComparer<TItem, TKey>(() => KeySelector)
        };
#endif
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(ViewState);
        GridColumnLayout.EnsureUniqueIds(Columns);

        if (!ReferenceEquals(DataSource, _dataSourceSeen))
        {
            _dataSourceSeen = DataSource;
            if (_rendered) _refreshPending = true;
        }

        // Take the parameter only when the parent hands in a different instance, so an unbound grid keeps its own state.
        if (!ReferenceEquals(ViewState, _viewStateSeen))
        {
            _viewStateSeen = ViewState;
            if (!ReferenceEquals(_state, ViewState))
            {
                if (!GridSortCycle.SameSorts(_state.Sorts, ViewState.Sorts)) _refreshPending = true;
                _state = ViewState;
            }
        }

        _visible = GridColumnLayout.Resolve(Columns, _state);
        _totalWidth = GridColumnLayout.TotalWidth(_visible);
        _active = GridNavigation.Clamp(_active, _totalCount ?? 0, _visible.Count);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        _rendered = true;

        if (firstRender)
            await StartObservingAsync();

        if (_revealPending && _module is not null)
        {
            _revealPending = false;
            await RevealActiveCellAsync();
        }

        if (_refreshPending && _virtualize is not null)
        {
            _refreshPending = false;
            await RefreshAsync();
        }
    }

    private async ValueTask<ItemsProviderResult<GridRow<TItem>>> LoadRowsAsync(ItemsProviderRequest request)
    {
        BeginLoad();
        try
        {
            // A Virtualize with no rows yet (first load, after none or a failure, or recreated for a new row height)
            // measures both of its spacers at once. A source that answers at once, such as the in-memory one, would
            // answer between the two, and against a known row count the second one means "the bottom is in view": the
            // grid would ask for the end of the list and show it. Later loads stay synchronous, so scrolling does not
            // flash placeholders.
            if (_totalCount is null or 0 || _loadedRowHeight != _rowHeight)
                await Task.Yield();

            var page = await DataSource.GetPageAsync(_state, request.StartIndex, request.Count, request.CancellationToken);

            var rows = new GridRow<TItem>[page.Items.Count];
            for (var i = 0; i < rows.Length; i++)
                rows[i] = new GridRow<TItem>(request.StartIndex + i, page.Items[i]);

            var activeWasShown = IsActiveCellRendered;
            _window = rows;
            _windowStart = request.StartIndex;

            var changed = _error is not null || _totalCount != page.TotalCount || activeWasShown != IsActiveCellRendered;
            _error = null;
            _totalCount = page.TotalCount;
            _loadedRowHeight = _rowHeight;
            _active = GridNavigation.Clamp(_active, page.TotalCount, _visible.Count);

            // aria-rowcount, the empty state and aria-activedescendant live outside Virtualize, which does not render them.
            if (changed) await InvokeAsync(StateHasChanged);

            return new ItemsProviderResult<GridRow<TItem>>(rows, page.TotalCount);
        }
        catch (OperationCanceledException)
        {
            throw; // Virtualize cancels a request that scrolling made stale
        }
        catch (Exception ex)
        {
            _error = ex;
            _totalCount = 0;
            _window = [];
            await InvokeAsync(StateHasChanged);
            await InvokeAsync(() => LoadFailed.InvokeAsync(ex));
            return new ItemsProviderResult<GridRow<TItem>>([], 0);
        }
        finally
        {
            EndLoad();
        }
    }

    // The loading indicator shows only for a load that takes longer than a moment, so a fast scroll does not flicker it.
    private void BeginLoad()
    {
        if (_pendingLoads++ > 0) return;
        _ = ShowLoadingAfterDelayAsync();
    }

    private async Task ShowLoadingAfterDelayAsync()
    {
        try
        {
            await Task.Delay(LoadingDelay);
            if (_pendingLoads > 0 && !_loading && !_disposed)
            {
                _loading = true;
                await InvokeAsync(StateHasChanged);
            }
        }
        catch (ObjectDisposedException)
        {
            // The grid went away while it waited.
        }
    }

    private void EndLoad()
    {
        if (--_pendingLoads > 0 || !_loading) return;
        _loading = false;
        if (!_disposed) _ = InvokeAsync(StateHasChanged);
    }

    private Task ClickSortAsync(GridColumnDefinition<TItem> column, MouseEventArgs e) =>
        ToggleSortAsync(column, e.ShiftKey || e.CtrlKey || e.MetaKey);

    private async Task ToggleSortAsync(GridColumnDefinition<TItem> column, bool additive)
    {
        if (!column.Sortable) return;

        _state = GridSortCycle.Next(_state, column.Id, additive);
        _refreshPending = true;
        await ViewStateChanged.InvokeAsync(_state);
    }

    private bool IsActiveCellRendered =>
        _active.IsHeader || (_active.Row >= _windowStart && _active.Row < _windowStart + _window.Length);

    private string CellId(GridCell cell) =>
        cell.IsHeader ? $"{_id}-h{cell.Column}" : $"{_id}-r{cell.Row}c{cell.Column}";

    private string CellId(int row, int column) => CellId(new GridCell(row, column));

    private bool IsActive(int row, int column) => _active.Row == row && _active.Column == column;

    private string? ActiveMark(int row, int column) => IsActive(row, column) ? "true" : null;

    private void OnKeyDown(string key, bool ctrl, bool shift, int pageRows) =>
        _ = RunAsync(() => HandleKeyAsync(key, ctrl, shift, pageRows));

    private void OnCellClick(int row, int column) =>
        _ = RunAsync(() =>
        {
            _active = GridNavigation.Clamp(new GridCell(row, column), _totalCount ?? 0, _visible.Count);
            StateHasChanged();
            return Task.CompletedTask;
        });

    // Work started from a JavaScript callback runs on the renderer's context, and a failure goes where an event
    // handler's failure goes, to the nearest error boundary.
    private async Task RunAsync(Func<Task> work)
    {
        try
        {
            await InvokeAsync(work);
        }
        catch (Exception ex)
        {
            await DispatchExceptionAsync(ex);
        }
    }

    internal async Task HandleKeyAsync(string key, bool ctrl, bool shift, int pageRows)
    {
        if (key is "Enter" or " ")
        {
            await ActivateAsync(key, shift);
            return;
        }

        var next = GridNavigation.Move(_active, key, ctrl, _totalCount ?? 0, _visible.Count, pageRows);
        if (next == _active) return;

        _revealPageRows = key is "PageUp" or "PageDown" ? next.Row - _active.Row : 0;
        _active = next;
        _revealPending = true;
        StateHasChanged();
    }

    // Enter or Space on a header sorts by it, and with Shift adds it to the sort. Space on a row selects it, the
    // keyboard twin of a click.
    private async Task ActivateAsync(string key, bool shift)
    {
        if (_active.IsHeader)
        {
            if (_active.Column < _visible.Count && _visible[_active.Column].Sortable)
            {
                await ToggleSortAsync(_visible[_active.Column], shift);
                StateHasChanged();
            }
        }
        else if (key == " " && Selectable)
        {
            var row = await GetRowAsync(_active.Row);
            if (row is { } found)
            {
                ToggleSelect(found.Item);
                StateHasChanged();
            }
        }
    }

    private async ValueTask<GridRow<TItem>?> GetRowAsync(int index)
    {
        var offset = index - _windowStart;
        if (offset >= 0 && offset < _window.Length) return _window[offset];

        // The row is not in the window, for example after the user scrolled away from it.
        var page = await DataSource.GetPageAsync(_state, index, 1);
        return page.Items.Count > 0 ? new GridRow<TItem>(index, page.Items[0]) : null;
    }

    private async Task RevealActiveCellAsync()
    {
        try
        {
            var pageRows = _revealPageRows;
            _revealPageRows = 0;
            await _module!.InvokeVoidAsync("reveal", _root, _active.Row, _active.Column, pageRows);
        }
        catch (JSDisconnectedException)
        {
            // The circuit ended.
        }
    }

    // A default EventCallback has no delegate, so Blazor attaches no click handler to rows when selection is off.
    private EventCallback<MouseEventArgs> RowClick(TItem item) =>
        Selectable ? EventCallback.Factory.Create<MouseEventArgs>(this, () => ToggleSelect(item)) : default;

    private void ToggleSelect(TItem item)
    {
        var key = KeySelector(item);
        if (!_selected.Remove(key))
            _selected.Add(key);

        _ = SelectionChanged.InvokeAsync(_selected.ToArray());
    }

    private bool IsSelected(TItem item) => Selectable && _selected.Contains(KeySelector(item));

    private string? AriaSelected(TItem item) => Selectable ? (IsSelected(item) ? "true" : "false") : null;

    // The place in the sort order is shown only when there is more than one sorted column to put in order.
    private int SortPosition(GridColumnDefinition<TItem> column) =>
        _state.Sorts.Count > 1 ? GridSortCycle.Priority(_state.Sorts, column.Id) : 0;

    private string OrderId(int column) => $"{_id}-o{column}";

    private GridSort? SortOf(GridColumnDefinition<TItem> column) =>
        _state.Sorts.FirstOrDefault(s => s.ColumnId == column.Id);

    private static string? AriaSort(GridColumnDefinition<TItem> column, GridSort? sort) =>
        !column.Sortable ? null : sort?.Direction switch
        {
            SortDirection.Ascending => "ascending",
            SortDirection.Descending => "descending",
            _ => "none"
        };

    private static string CellStyle(GridColumnDefinition<TItem> column) =>
        $"width:{Px(GridColumnLayout.EffectiveWidth(column))}";

    private static string TextAlignment(GridColumnDefinition<TItem> column) =>
        AlignmentName(GridCellFormatter.ResolveTextAlignment(column));

    private static string CaptionAlignment(GridColumnDefinition<TItem> column) =>
        AlignmentName(GridCellFormatter.ResolveCaptionAlignment(column));

    private static string AlignmentName(GridTextAlignment alignment) => alignment switch
    {
        GridTextAlignment.Right => "end",
        GridTextAlignment.Center => "center",
        _ => "start"
    };

    private static string TypeName(GridColumnDefinition<TItem> column) => column.Type switch
    {
        GridColumnType.Number => "number",
        GridColumnType.Date => "date",
        GridColumnType.Boolean => "boolean",
        _ => "text"
    };

    // Always the invariant culture: a decimal comma would make "32,5px" invalid CSS.
    private static string Px(double value) => value.ToString("0.##", CultureInfo.InvariantCulture) + "px";

    private static double DefaultRowHeight(GridDensity density) => density switch
    {
        GridDensity.Compact => 28,
        GridDensity.Comfortable => 40,
        _ => 32
    };

    private IEnumerable<KeyValuePair<string, object>> RootAttributes
    {
        get
        {
            var attributes = new Dictionary<string, object>();
            if (AdditionalAttributes is not null)
            {
                foreach (var pair in AdditionalAttributes)
                    attributes[pair.Key] = pair.Value;
            }

            attributes["class"] = attributes.TryGetValue("class", out var cls) ? $"mod-grid {cls}" : "mod-grid";
            attributes["style"] = attributes.TryGetValue("style", out var style)
                ? $"--mod-grid-total-width:{Px(_totalWidth)};{style}"
                : $"--mod-grid-total-width:{Px(_totalWidth)}";
            attributes["role"] = "grid";
            attributes["tabindex"] = "0"; // the one tab stop; the active cell moves inside it
            if (_loading) attributes["aria-busy"] = "true";
            if (IsActiveCellRendered && _visible.Count > 0) attributes["aria-activedescendant"] = CellId(_active);
            attributes["aria-colcount"] = _visible.Count.ToString(CultureInfo.InvariantCulture);
            attributes["data-density"] = Density.ToString().ToLowerInvariant();
            attributes["data-sort-icon"] = SortIcon.ToString().ToLowerInvariant();
            if (AriaLabel is not null) attributes["aria-label"] = AriaLabel;
            if (_totalCount is { } total) attributes["aria-rowcount"] = (total + 1).ToString(CultureInfo.InvariantCulture); // + the header row
            if (Selectable) attributes["aria-multiselectable"] = "true";
            return attributes;
        }
    }

    private async Task StartObservingAsync()
    {
        try
        {
            _module = await JS.InvokeAsync<IJSObjectReference>("import", ModulePath);
            _callback = DotNetObjectReference.Create(new GridInteropCallback(OnMetricsChanged, OnKeyDown, OnCellClick));
            var first = await _module.InvokeAsync<double[]>("observeRowHeight", _probe, _callback);
            _watcherIds.Add(first[0]);
            ApplyMetrics(first[1], first[2] > 0);
            _watcherIds.Add(await _module.InvokeAsync<double>("attachInput", _root, _callback));
        }
        catch (JSDisconnectedException)
        {
            // The circuit ended before the first render finished.
        }
    }

    private void OnMetricsChanged(double height, bool coarse) =>
        _ = InvokeAsync(() => ApplyMetrics(height, coarse));

    private void ApplyMetrics(double height, bool coarse)
    {
        // A probe that is not laid out, for example inside a hidden tab, measures 0. Keep the last good height.
        if (height <= 0) return;

        if (height == _rowHeight && coarse == _coarse) return;

        _rowHeight = height;
        _coarse = coarse;
        StateHasChanged();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        try
        {
            if (_module is not null)
            {
                foreach (var id in _watcherIds)
                    await _module.InvokeVoidAsync("stopObserving", id);

                await _module.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // Nothing left to clean up in the browser.
        }

        _callback?.Dispose();
        GC.SuppressFinalize(this);
    }
}
