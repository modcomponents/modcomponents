namespace ModComponents.DataGrid;

/// <summary>How tall the rows are. A touch screen always gets at least 44 px, whatever this says.</summary>
public enum GridDensity
{
    /// <summary>28 px rows and 8 px cell padding.</summary>
    Compact,

    /// <summary>32 px rows and 12 px cell padding.</summary>
    Default,

    /// <summary>40 px rows and 16 px cell padding.</summary>
    Comfortable
}

/// <summary>The icon style of the sort indicator in a column header.</summary>
public enum GridSortIconStyle
{
    /// <summary>Up and down arrows.</summary>
    Arrow,

    /// <summary>Up and down chevrons.</summary>
    Chevron
}
