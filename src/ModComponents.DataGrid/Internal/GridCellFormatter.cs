using System.Globalization;

namespace ModComponents.DataGrid.Internal;

/// <summary>Turns a cell value into the text the grid shows.</summary>
internal static class GridCellFormatter
{
    public static string Format<TItem>(GridColumnDefinition<TItem> column, object? value, CultureInfo? culture = null)
    {
        if (value is null) return "";

        culture ??= CultureInfo.CurrentCulture;

        if (value is IFormattable formattable)
        {
            var format = column.Format;

            // A date column shows no time of day unless the app asks for one.
            if (format is null && column.Type == GridColumnType.Date && value is DateTime or DateTimeOffset or DateOnly)
                format = "d";

            if (format is not null)
                return formattable.ToString(format, culture);
        }

        return Convert.ToString(value, culture) ?? "";
    }

    public static GridTextAlignment ResolveTextAlignment<TItem>(GridColumnDefinition<TItem> column) =>
        column.TextAlignment != GridTextAlignment.Auto
            ? column.TextAlignment
            : column.Type == GridColumnType.Number ? GridTextAlignment.Right : GridTextAlignment.Left;

    public static GridTextAlignment ResolveCaptionAlignment<TItem>(GridColumnDefinition<TItem> column) =>
        column.CaptionAlignment != GridTextAlignment.Auto
            ? column.CaptionAlignment
            : ResolveTextAlignment(column);
}
