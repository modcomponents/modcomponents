using ModComponents.DataGrid.Internal;

namespace ModComponents.DataGrid;

/// <summary>
/// Serves rows from a list held in memory. The sorted result is cached and rebuilt only when the sort order or the
/// source list changes, so scrolling just slices the cache.
/// </summary>
/// <typeparam name="TItem">The row type.</typeparam>
public sealed class InMemoryGridDataSource<TItem> : IGridDataSource<TItem>
{
    private readonly Dictionary<string, GridColumnDefinition<TItem>> _columns;
    private IReadOnlyList<TItem> _source;
    private IReadOnlyList<GridSort>? _cachedSorts;
    private List<TItem> _cachedResult = [];

    /// <summary>Creates a source over <paramref name="source"/>.</summary>
    /// <param name="source">The rows. The list is read, never changed. Replace it with <see cref="SetSource"/>.</param>
    /// <param name="columns">The column definitions, which supply the value selector for each sort key.</param>
    public InMemoryGridDataSource(IReadOnlyList<TItem> source, IReadOnlyList<GridColumnDefinition<TItem>> columns)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(columns);
        GridColumnLayout.EnsureUniqueIds(columns);

        _source = source;
        _columns = columns.ToDictionary(c => c.Id, StringComparer.Ordinal);
    }

    /// <summary>
    /// Replaces the source list. The grid shows the new rows after its <c>RefreshAsync</c> is called.
    /// </summary>
    public void SetSource(IReadOnlyList<TItem> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _source = source;
        _cachedSorts = null;
    }

    /// <inheritdoc />
    public ValueTask<GridPage<TItem>> GetPageAsync(
        GridViewState viewState,
        int startIndex,
        int count,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(viewState);
        cancellationToken.ThrowIfCancellationRequested();

        if (_cachedSorts is null || !GridSortCycle.SameSorts(_cachedSorts, viewState.Sorts))
        {
            _cachedResult = Apply(viewState.Sorts);
            _cachedSorts = viewState.Sorts.ToArray();
        }

        var start = Math.Clamp(startIndex, 0, _cachedResult.Count);
        var length = Math.Clamp(count, 0, _cachedResult.Count - start);

        return ValueTask.FromResult(new GridPage<TItem>(_cachedResult.GetRange(start, length), _cachedResult.Count));
    }

    private List<TItem> Apply(IReadOnlyList<GridSort> sorts)
    {
        IOrderedEnumerable<TItem>? ordered = null;

        foreach (var sort in sorts)
        {
            // A sort on a column this source does not know is skipped, as a stale saved view may name a removed column.
            if (!_columns.TryGetValue(sort.ColumnId, out var column)) continue;

            var key = column.ValueSelector;
            var descending = sort.Direction == SortDirection.Descending;

            ordered = ordered is null
                ? (descending
                    ? _source.OrderByDescending(key, ValueComparer.Instance)
                    : _source.OrderBy(key, ValueComparer.Instance))
                : (descending
                    ? ordered.ThenByDescending(key, ValueComparer.Instance)
                    : ordered.ThenBy(key, ValueComparer.Instance));
        }

        // OrderBy is stable, so equal rows keep their source order. With no sort the result is a copy of the source.
        return (ordered ?? (IEnumerable<TItem>)_source).ToList();
    }
}
