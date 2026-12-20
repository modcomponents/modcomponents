namespace ModComponents.DataGrid.Internal;

/// <summary>
/// The header click: ascending, then descending, then no sort. A plain click sorts by that column alone. An additive
/// click (Shift) adds the column to the sorts already there, as a tie-breaker after them.
/// </summary>
internal static class GridSortCycle
{
    public static GridViewState Next(GridViewState state, string columnId, bool additive = false)
    {
        var index = FindIndex(state.Sorts, columnId);
        SortDirection? next = index < 0
            ? SortDirection.Ascending
            : state.Sorts[index].Direction == SortDirection.Ascending ? SortDirection.Descending : null;

        if (!additive)
            return state with { Sorts = next is { } only ? [new GridSort(columnId, only)] : [] };

        // The column keeps its place in the order while it cycles, and leaves it only after descending.
        var sorts = state.Sorts.ToList();
        if (index < 0)
            sorts.Add(new GridSort(columnId, SortDirection.Ascending));
        else if (next is { } direction)
            sorts[index] = new GridSort(columnId, direction);
        else
            sorts.RemoveAt(index);

        return state with { Sorts = sorts };
    }

    /// <summary>The place of a column in the sort order, counting from 1, or 0 when it is not sorted.</summary>
    public static int Priority(IReadOnlyList<GridSort> sorts, string columnId) => FindIndex(sorts, columnId) + 1;

    public static bool SameSorts(IReadOnlyList<GridSort> a, IReadOnlyList<GridSort> b) => a.SequenceEqual(b);

    private static int FindIndex(IReadOnlyList<GridSort> sorts, string columnId)
    {
        for (var i = 0; i < sorts.Count; i++)
            if (sorts[i].ColumnId == columnId) return i;
        return -1;
    }
}
