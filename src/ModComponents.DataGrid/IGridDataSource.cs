namespace ModComponents.DataGrid;

/// <summary>A window of rows and the number of rows the whole view holds.</summary>
/// <typeparam name="TItem">The row type.</typeparam>
/// <param name="Items">The rows of the window.</param>
/// <param name="TotalCount">The number of rows in the view, not only in the window.</param>
public sealed record GridPage<TItem>(IReadOnlyList<TItem> Items, int TotalCount);

/// <summary>
/// Where the grid gets rows. The grid never asks for the whole list, only for a window, so an implementation can
/// be an in-memory list or a call to a server.
/// </summary>
/// <typeparam name="TItem">The row type.</typeparam>
public interface IGridDataSource<TItem>
{
    /// <summary>Returns the rows from <paramref name="startIndex"/>, at most <paramref name="count"/> of them.</summary>
    /// <param name="viewState">The view to apply: the sort order, for now.</param>
    /// <param name="startIndex">The index of the first row wanted, counted in the view.</param>
    /// <param name="count">The most rows wanted.</param>
    /// <param name="cancellationToken">Signals that the window is no longer wanted, for example because the user scrolled on.</param>
    ValueTask<GridPage<TItem>> GetPageAsync(
        GridViewState viewState,
        int startIndex,
        int count,
        CancellationToken cancellationToken = default);
}
