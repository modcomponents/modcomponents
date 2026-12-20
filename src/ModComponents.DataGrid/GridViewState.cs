namespace ModComponents.DataGrid;

/// <summary>The direction of a sort.</summary>
public enum SortDirection
{
    /// <summary>Smallest first.</summary>
    Ascending,

    /// <summary>Largest first.</summary>
    Descending
}

/// <summary>One sort key: a column and a direction.</summary>
/// <param name="ColumnId">The id of the column to sort by.</param>
/// <param name="Direction">The direction.</param>
public sealed record GridSort(string ColumnId, SortDirection Direction);

/// <summary>
/// What the user has set up: which columns show, and how rows are sorted. It is plain data, with no delegates and no
/// component references, so it can be saved, restored, or proposed by something other than the user.
/// Filters and grouping join this record in later versions.
/// </summary>
public sealed record GridViewState
{
    /// <summary>
    /// The visible column ids in display order. Null shows the columns whose <c>Visible</c> flag is set, in their
    /// <c>VisibleIndex</c> and definition order. Unknown ids are ignored.
    /// </summary>
    public IReadOnlyList<string>? Columns { get; init; }

    /// <summary>The sort keys, most significant first. The header click in version 0.1 sets at most one.</summary>
    public IReadOnlyList<GridSort> Sorts { get; init; } = [];

    /// <summary>A view state with nothing set.</summary>
    public static GridViewState Empty { get; } = new();
}
