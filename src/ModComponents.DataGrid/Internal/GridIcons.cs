using Microsoft.AspNetCore.Components;

namespace ModComponents.DataGrid.Internal;

/// <summary>
/// Inline sort icons, so the grid needs no icon font or package and the icons take the text color through
/// <c>currentColor</c>. The paths are 16 px regular icons from Fluent UI System Icons (MIT, see THIRD-PARTY-NOTICES.md).
/// </summary>
internal static class GridIcons
{
    private const string ArrowUpPath = "M7.5 13.5a.5.5 0 0 0 1 0V3.8l3.63 4.03a.5.5 0 0 0 .74-.66l-4.5-5a.5.5 0 0 0-.74 0l-4.5 5a.5.5 0 0 0 .74.66L7.5 3.8z";
    private const string ArrowDownPath = "M8.5 2.5a.5.5 0 1 0-1 0v9.7L3.87 8.17a.5.5 0 1 0-.74.66l4.5 5a.5.5 0 0 0 .74 0l4.5-5a.5.5 0 0 0-.74-.66L8.5 12.2z";
    private const string ArrowSortPath = "M4.85 2.15a.5.5 0 0 0-.7 0l-3 3a.5.5 0 1 0 .7.7L4 3.71v9.79a.5.5 0 0 0 1 0V3.7l2.15 2.15a.5.5 0 1 0 .7-.7zm6.3 11.71c.2.19.5.19.7 0l3-2.9a.5.5 0 1 0-.7-.72L12 12.32V2.5a.5.5 0 0 0-1 0v9.82l-2.15-2.08a.5.5 0 1 0-.7.72z";
    private const string ChevronUpPath = "M3.15 10.35c.2.2.5.2.7 0L8 6.21l4.15 4.14a.5.5 0 0 0 .7-.7l-4.5-4.5a.5.5 0 0 0-.7 0l-4.5 4.5a.5.5 0 0 0 0 .7";
    private const string ChevronDownPath = "M3.15 5.65c.2-.2.5-.2.7 0L8 9.79l4.15-4.14a.5.5 0 0 1 .7.7l-4.5 4.5a.5.5 0 0 1-.7 0l-4.5-4.5a.5.5 0 0 1 0-.7";
    private const string ChevronUpDownPath = "M4.15 6.35c.2.2.5.2.7 0L8 3.21l3.15 3.14a.5.5 0 0 0 .7-.7l-3.5-3.5a.5.5 0 0 0-.7 0l-3.5 3.5a.5.5 0 0 0 0 .7m0 3.3c.2-.2.5-.2.7 0L8 12.79l3.15-3.14a.5.5 0 0 1 .7.7l-3.5 3.5a.5.5 0 0 1-.7 0l-3.5-3.5a.5.5 0 0 1 0-.7";

    private static MarkupString Svg(string kind, string path) =>
        new($"<svg class=\"mod-icon\" data-icon=\"{kind}\" viewBox=\"0 0 16 16\" width=\"16\" height=\"16\" aria-hidden=\"true\" focusable=\"false\"><path fill=\"currentColor\" d=\"{path}\"/></svg>");

    /// <summary>Both icon sets for one sort state, so a data attribute on the grid root picks the style.</summary>
    public static MarkupString SortIcons(SortDirection? direction) => direction switch
    {
        SortDirection.Ascending => new(Svg("arrow", ArrowUpPath).Value + Svg("chevron", ChevronUpPath).Value),
        SortDirection.Descending => new(Svg("arrow", ArrowDownPath).Value + Svg("chevron", ChevronDownPath).Value),
        _ => new(Svg("arrow", ArrowSortPath).Value + Svg("chevron", ChevronUpDownPath).Value)
    };
}
