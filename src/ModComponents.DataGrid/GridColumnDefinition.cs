namespace ModComponents.DataGrid;

/// <summary>The kind of value a column holds. It decides alignment and the default cell format.</summary>
public enum GridColumnType
{
    /// <summary>Free text.</summary>
    Text,

    /// <summary>A number, of any numeric type. Right aligned by default.</summary>
    Number,

    /// <summary>A date. Shown without a time of day unless a format says otherwise.</summary>
    Date,

    /// <summary>A true or false value.</summary>
    Boolean
}

/// <summary>Where a column is pinned. Not applied in version 0.1.</summary>
public enum GridColumnFixedPosition
{
    /// <summary>The column scrolls with the others.</summary>
    None,

    /// <summary>Pinned to the left edge.</summary>
    Left,

    /// <summary>Pinned to the right edge.</summary>
    Right
}

/// <summary>Horizontal alignment of cell text or of a column caption.</summary>
public enum GridTextAlignment
{
    /// <summary>Numbers align right, everything else left.</summary>
    Auto,

    /// <summary>Align left.</summary>
    Left,

    /// <summary>Center.</summary>
    Center,

    /// <summary>Align right.</summary>
    Right
}

/// <summary>
/// Describes one column. The column list is code, not markup, so a column is a value selector and not a property name.
/// </summary>
/// <typeparam name="TItem">The row type.</typeparam>
public sealed class GridColumnDefinition<TItem>
{
    /// <summary>A unique identifier. It is what the view state refers to, and plays the role of a field name.</summary>
    public required string Id { get; init; }

    /// <summary>The caption shown in the header.</summary>
    public required string Title { get; init; }

    /// <summary>Reads the cell value from a row.</summary>
    public required Func<TItem, object?> ValueSelector { get; init; }

    /// <summary>The kind of value. Defaults to <see cref="GridColumnType.Text"/>.</summary>
    public GridColumnType Type { get; init; } = GridColumnType.Text;

    /// <summary>The width in CSS pixels.</summary>
    public double Width { get; init; } = 150;

    /// <summary>The smallest width in CSS pixels. A column is never drawn narrower than this.</summary>
    public double MinWidth { get; init; } = 50;

    /// <summary>A .NET format string applied to <see cref="IFormattable"/> values, such as <c>N2</c> or <c>yyyy-MM-dd</c>.</summary>
    public string? Format { get; init; }

    /// <summary>Whether a click on the header sorts by this column.</summary>
    public bool Sortable { get; init; } = true;

    /// <summary>
    /// Whether the column shows when the view state does not list columns. When the view state lists column ids,
    /// the list decides and this flag is not consulted.
    /// </summary>
    public bool Visible { get; init; } = true;

    /// <summary>
    /// Position among the visible columns when the view state does not list columns. Columns without an index keep
    /// their definition order after the ones that have one.
    /// </summary>
    public int? VisibleIndex { get; init; }

    /// <summary>Whether the column appears in the column chooser. The chooser itself arrives after version 0.1.</summary>
    public bool ShowInColumnChooser { get; init; } = true;

    /// <summary>Alignment of the cell text. <see cref="GridTextAlignment.Auto"/> follows the column type.</summary>
    public GridTextAlignment TextAlignment { get; init; } = GridTextAlignment.Auto;

    /// <summary>Alignment of the header caption. <see cref="GridTextAlignment.Auto"/> follows the text alignment.</summary>
    public GridTextAlignment CaptionAlignment { get; init; } = GridTextAlignment.Auto;

    /// <summary>Whether the column can be reordered by dragging. Not applied in version 0.1.</summary>
    public bool AllowReorder { get; init; } = true;

    /// <summary>Whether the column can be resized. Not applied in version 0.1.</summary>
    public bool AllowResize { get; init; } = true;

    /// <summary>Where the column is pinned. Not applied in version 0.1.</summary>
    public GridColumnFixedPosition FixedPosition { get; init; } = GridColumnFixedPosition.None;

    /// <summary>Whether the column is included in an export. Export arrives after version 0.1.</summary>
    public bool ExportEnabled { get; init; } = true;

    /// <summary>The column width in an export, in CSS pixels. Defaults to <see cref="Width"/>.</summary>
    public double? ExportWidth { get; init; }
}
