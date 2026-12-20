using System.Globalization;

namespace ModComponents.DataGrid.Internal;

/// <summary>
/// The one comparer for cell values, so every place that orders values agrees on what "bigger" means.
/// Nulls come first, numbers compare by value whatever their type, and text compares without regard to case.
/// </summary>
internal sealed class ValueComparer : IComparer<object?>
{
    public static ValueComparer Instance { get; } = new();

    public int Compare(object? x, object? y)
    {
        if (x is null && y is null) return 0;
        if (x is null) return -1;
        if (y is null) return 1;

        // Culture-sensitive, case-sensitive CompareTo would win for two strings if this came after the IComparable branch.
        if (x is string sx && y is string sy)
            return string.Compare(sx, sy, StringComparison.OrdinalIgnoreCase);

        if (x.GetType() == y.GetType() && x is IComparable cx)
            return cx.CompareTo(y);

        if (IsNumeric(x) && IsNumeric(y))
            return CompareNumbers(x, y);

        if (TryGetInstant(x, out var ix) && TryGetInstant(y, out var iy))
            return ix.CompareTo(iy);

        return string.Compare(
            Convert.ToString(x, CultureInfo.InvariantCulture),
            Convert.ToString(y, CultureInfo.InvariantCulture),
            StringComparison.OrdinalIgnoreCase);
    }

    // Floating point goes through double, because decimal cannot hold NaN, infinity or the largest doubles.
    private static int CompareNumbers(object x, object y)
    {
        if (x is float or double || y is float or double)
            return Convert.ToDouble(x, CultureInfo.InvariantCulture)
                .CompareTo(Convert.ToDouble(y, CultureInfo.InvariantCulture));

        return Convert.ToDecimal(x, CultureInfo.InvariantCulture)
            .CompareTo(Convert.ToDecimal(y, CultureInfo.InvariantCulture));
    }

    private static bool IsNumeric(object o) =>
        o is sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal;

    // DateTime, DateTimeOffset and DateOnly compare with each other. A DateTime of unspecified kind counts as local time.
    private static bool TryGetInstant(object o, out DateTimeOffset value)
    {
        switch (o)
        {
            case DateTimeOffset dto:
                value = dto;
                return true;
            case DateTime dt:
                value = new DateTimeOffset(dt.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(dt, DateTimeKind.Local) : dt);
                return true;
            case DateOnly d:
                value = new DateTimeOffset(d.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local));
                return true;
            default:
                value = default;
                return false;
        }
    }
}
