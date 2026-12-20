namespace ModComponents.DataGrid.Internal;

/// <summary>Two rows are the same row when their keys are equal. Used by Virtualize on .NET 11 and later.</summary>
internal sealed class GridRowComparer<TItem, TKey>(Func<Func<TItem, TKey>> keySelector) : IEqualityComparer<GridRow<TItem>>
    where TKey : notnull
{
    public bool Equals(GridRow<TItem> x, GridRow<TItem> y) =>
        EqualityComparer<TKey>.Default.Equals(keySelector()(x.Item), keySelector()(y.Item));

    public int GetHashCode(GridRow<TItem> obj) =>
        EqualityComparer<TKey>.Default.GetHashCode(keySelector()(obj.Item));
}
