# ModComponents.DataGrid

A virtualized data grid for Blazor. Version 0.1: columns, click-to-sort on one or several columns, visible columns and their order, a data source interface, light and dark themes, and plain CSS you can restyle with tokens. No dependencies beyond Blazor.

```
dotnet add package ModComponents.DataGrid
```

Targets .NET 9, .NET 10 and .NET 11. Runs in Blazor WebAssembly, Blazor Server and Blazor Web Apps, because it is a Razor class library.

## Use it

Link the stylesheet once, in `index.html` or `App.razor`:

```html
<link rel="stylesheet" href="_content/ModComponents.DataGrid/mod-datagrid.css" />
```

Describe the columns in code and give the grid a data source:

```razor
@using ModComponents.DataGrid

<ModDataGrid TItem="Lease" TKey="int"
             Columns="_columns"
             DataSource="_source"
             KeySelector="l => l.Id"
             AriaLabel="Leases" />

@code {
    private readonly IReadOnlyList<GridColumnDefinition<Lease>> _columns =
    [
        new() { Id = "tenant", Title = "Tenant", ValueSelector = l => l.Tenant, Width = 200 },
        new() { Id = "rent", Title = "Monthly rent", Type = GridColumnType.Number, Format = "C2", ValueSelector = l => l.Rent },
        new() { Id = "start", Title = "Start", Type = GridColumnType.Date, ValueSelector = l => l.Start }
    ];

    private InMemoryGridDataSource<Lease> _source = default!;

    protected override void OnInitialized() => _source = new(leases, _columns);
}
```

The grid fills a box 30 rem high by default. To fill its parent, give the parent a height and set `--mod-grid-height: 100%` on the grid.

### The view state

What the user has set up lives in a plain `GridViewState`: the visible column ids in order, and the sort. It has no delegates, so it can be saved, restored, or set from code.

```razor
<ModDataGrid ... @bind-ViewState="_view" />

@code {
    private GridViewState _view = new() { Columns = ["tenant", "rent"], Sorts = [new("rent", SortDirection.Descending)] };
}
```

`Columns = null` shows every column whose `Visible` flag is set, ordered by `VisibleIndex`.

### Sorting on several columns

A click sorts by one column: ascending, descending, then none. Shift-click (or Ctrl or Cmd-click) adds a column to the sort, after the ones already there, and cycles it the same way without moving it in the order. Once two or more columns are sorted, each header shows its place (1, 2, ...), and a screen reader reads "Sort priority 2 of 2". A plain click goes back to one column. From the keyboard, Shift+Enter or Shift+Space on a header does the same.

The order is the order of `GridViewState.Sorts`, so it can be saved, restored or set from code. `InMemoryGridDataSource` sorts by the list in order, with ties keeping their source order. A custom data source gets the full list and applies it.

A touch screen has no Shift key, so for now a phone sorts by one column. A column menu in a later version will add the others.

### Your own data source

The grid never asks for the whole list, only for a window of rows. Implement `IGridDataSource<TItem>` to serve rows from anywhere:

```csharp
ValueTask<GridPage<TItem>> GetPageAsync(GridViewState viewState, int startIndex, int count, CancellationToken ct);
```

Return the rows of the window and the total row count. The token is cancelled when the user scrolls past a window before it arrives. After your data changes, call `RefreshAsync()` on the grid.

## Theming

Every color, size and radius is a CSS custom property, in the cascade layers `mod.tokens` and `mod.components`. Override a token on `:root`, on a wrapper, or on the grid:

```css
:root { --mod-color-accent: #8a2be2; }
.my-grid { --mod-grid-row-height: 36px; --mod-grid-cell-padding-x: 16px; }
```

Light and dark follow the system. Set `data-mod-theme="light"` or `"dark"` on any ancestor to override. High contrast (`forced-colors`) and reduced motion are handled. See [docs/theming.md](https://github.com/ModComponents/ModComponents/blob/main/docs/theming.md) for the token list.

`Density` sets the row height (28, 32 or 40 px at the default text size). Row heights, the font size and the cell padding are in `rem`, so rows grow with the browser's text size setting. A touch screen always gets at least 44 px rows.

## Empty, loading and failed

A data source with no rows shows "No rows to show." under the header. A data source that throws shows "Rows could not be loaded." and a Try again button, and raises `LoadFailed` with the exception, which is the place to log it. The message of the exception is not put in the page. Replace either text with your own:

```razor
<ModDataGrid ...>
    <EmptyContent><em>No leases match.</em></EmptyContent>
    <ErrorContent Context="ex">Could not reach the lease service. <button @onclick="() => _grid.RefreshAsync()">Retry</button></ErrorContent>
</ModDataGrid>
```

While a load takes longer than 150 ms the grid sets `aria-busy` and shows a thin progress bar under the header. A fast load shows nothing.

## Keyboard

The grid is one tab stop. Inside it, the active cell is announced with `aria-activedescendant` and shows a focus ring when you use the keyboard.

| Key | Does |
| --- | --- |
| Arrow keys | Move one cell. The header is the row above the first data row |
| Home, End | First and last cell of the row |
| Ctrl+Home, Ctrl+End | First and last cell of the grid |
| Page Up, Page Down | Move and scroll by a screenful |
| Enter or Space on a header | Sort by that column. With Shift, add it to the sort |
| Space on a row | Select or deselect it, when `Selectable` is set |

A click or tap puts the active cell where you pointed. The sort buttons in the headers stay clickable but are not tab stops, because the grid is.

## Accessibility and browsers

The grid uses the ARIA grid roles with `aria-rowcount`, `aria-rowindex`, `aria-colcount`, `aria-colindex` and `aria-sort`. Headers hold real buttons, reached by keyboard through the active cell. The suite checks WCAG 2.2 AA with axe in light and dark, and runs in Chromium, Firefox and WebKit with touch emulation. Chrome, Edge, Firefox and Safari are supported, including Safari on iPhone and iPad.

## What is not in 0.1

Filtering, grouping, totals, editing, frozen columns, column resizing and reordering, export, live data, server-side paging, and the column chooser. The `FixedPosition`, `AllowResize`, `AllowReorder` and export settings exist on the column definition and have no effect yet. Selection is one row at a time toggled, with no range selection.

MIT licensed.
