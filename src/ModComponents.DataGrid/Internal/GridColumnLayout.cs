namespace ModComponents.DataGrid.Internal;

/// <summary>Works out which columns show, and in what order.</summary>
internal static class GridColumnLayout
{
    /// <summary>Throws when two columns share an id, because the view state could not tell them apart.</summary>
    public static void EnsureUniqueIds<TItem>(IReadOnlyList<GridColumnDefinition<TItem>> columns)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var column in columns)
        {
            if (!seen.Add(column.Id))
                throw new InvalidOperationException($"Column id '{column.Id}' is used by more than one column. Column ids must be unique.");
        }
    }

    public static IReadOnlyList<GridColumnDefinition<TItem>> Resolve<TItem>(
        IReadOnlyList<GridColumnDefinition<TItem>> columns,
        GridViewState viewState)
    {
        if (viewState.Columns is { } ids)
        {
            var byId = columns.ToDictionary(c => c.Id, StringComparer.Ordinal);
            var result = new List<GridColumnDefinition<TItem>>(ids.Count);
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in ids)
            {
                if (byId.TryGetValue(id, out var column) && used.Add(id))
                    result.Add(column);
            }

            return result;
        }

        // OrderBy is stable, so columns without an index keep their definition order.
        return columns
            .Where(c => c.Visible)
            .OrderBy(c => c.VisibleIndex ?? int.MaxValue)
            .ToList();
    }

    public static double EffectiveWidth<TItem>(GridColumnDefinition<TItem> column) =>
        Math.Max(column.Width, column.MinWidth);

    public static double TotalWidth<TItem>(IReadOnlyList<GridColumnDefinition<TItem>> columns) =>
        columns.Sum(EffectiveWidth);
}
