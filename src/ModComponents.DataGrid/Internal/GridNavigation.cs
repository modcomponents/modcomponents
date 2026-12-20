namespace ModComponents.DataGrid.Internal;

/// <summary>A cell by position. <see cref="Row"/> is -1 for the header row, otherwise the zero-based index of the data row.</summary>
internal readonly record struct GridCell(int Row, int Column)
{
    /// <summary>The row value of the header row.</summary>
    public const int HeaderRow = -1;

    /// <summary>Whether the cell is a column header.</summary>
    public bool IsHeader => Row == HeaderRow;
}

/// <summary>Where a navigation key takes the active cell. Pure arithmetic, so it is tested without a browser.</summary>
internal static class GridNavigation
{
    /// <summary>
    /// Returns the cell reached from <paramref name="from"/> by <paramref name="key"/> (a DOM <c>KeyboardEvent.key</c>
    /// value), clamped to the grid. A key that does not navigate returns the starting cell, clamped.
    /// </summary>
    /// <param name="from">The active cell.</param>
    /// <param name="key">The key.</param>
    /// <param name="ctrl">Whether Ctrl is held, which turns Home and End into first and last cell of the grid.</param>
    /// <param name="rowCount">The number of data rows.</param>
    /// <param name="columnCount">The number of visible columns.</param>
    /// <param name="pageRows">How many rows PageUp and PageDown move, which is the number of rows in view.</param>
    public static GridCell Move(GridCell from, string key, bool ctrl, int rowCount, int columnCount, int pageRows)
    {
        if (columnCount <= 0) return from;

        var lastRow = Math.Max(rowCount, 0) - 1;
        var lastColumn = columnCount - 1;
        var row = Math.Clamp(from.Row, GridCell.HeaderRow, lastRow);
        var column = Math.Clamp(from.Column, 0, lastColumn);
        pageRows = Math.Max(pageRows, 1);

        return key switch
        {
            "ArrowDown" => new GridCell(Math.Min(row + 1, lastRow), column),
            "ArrowUp" => new GridCell(Math.Max(row - 1, GridCell.HeaderRow), column),
            "ArrowRight" => new GridCell(row, Math.Min(column + 1, lastColumn)),
            "ArrowLeft" => new GridCell(row, Math.Max(column - 1, 0)),
            "Home" => ctrl ? new GridCell(GridCell.HeaderRow, 0) : new GridCell(row, 0),
            "End" => ctrl ? new GridCell(lastRow, lastColumn) : new GridCell(row, lastColumn),
            "PageDown" => new GridCell(Math.Min(row + pageRows, lastRow), column),
            // From a data row a page up stops at the first data row; the header is one ArrowUp further.
            "PageUp" => new GridCell(row <= 0 ? row : Math.Max(row - pageRows, 0), column),
            _ => new GridCell(row, column)
        };
    }

    /// <summary>Keeps a cell inside the grid after the rows or columns changed.</summary>
    public static GridCell Clamp(GridCell cell, int rowCount, int columnCount) =>
        new(Math.Clamp(cell.Row, GridCell.HeaderRow, Math.Max(rowCount, 0) - 1), Math.Clamp(cell.Column, 0, Math.Max(columnCount, 1) - 1));
}
