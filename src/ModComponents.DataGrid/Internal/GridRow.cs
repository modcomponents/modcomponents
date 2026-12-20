namespace ModComponents.DataGrid.Internal;

/// <summary>A row with its absolute position in the view, which the grid needs for <c>aria-rowindex</c>.</summary>
internal readonly record struct GridRow<TItem>(int Index, TItem Item);
