using System.Globalization;
using System.Text.RegularExpressions;

namespace ModComponents.DataGrid.BrowserTests;

/// <summary>WCAG 2.x contrast ratio between two CSS colors as a browser reports them from getComputedStyle.</summary>
internal static partial class Contrast
{
    public static double Ratio(string foreground, string background, string? under = null)
    {
        var bg = Parse(background);
        if (under is not null) bg = Over(bg, Parse(under));
        var fg = Over(Parse(foreground), bg);
        var l1 = Luminance(fg);
        var l2 = Luminance(bg);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    // (r, g, b, a), each 0..1
    private static (double R, double G, double B, double A) Parse(string css)
    {
        css = css.Trim();
        var m = RgbPattern().Match(css);
        if (m.Success)
        {
            var parts = m.Groups[1].Value.Split([',', ' ', '/'], StringSplitOptions.RemoveEmptyEntries);
            var a = parts.Length > 3 ? ParseNumber(parts[3]) : 1;
            return (ParseNumber(parts[0]) / 255, ParseNumber(parts[1]) / 255, ParseNumber(parts[2]) / 255, a);
        }

        m = ColorPattern().Match(css);
        if (m.Success)
        {
            var parts = m.Groups[1].Value.Split([' ', '/'], StringSplitOptions.RemoveEmptyEntries);
            var a = parts.Length > 3 ? ParseNumber(parts[3]) : 1;
            return (ParseNumber(parts[0]), ParseNumber(parts[1]), ParseNumber(parts[2]), a);
        }

        throw new FormatException($"Cannot read the color '{css}'.");
    }

    private static double ParseNumber(string s) =>
        s.EndsWith('%') ? double.Parse(s[..^1], CultureInfo.InvariantCulture) / 100 : double.Parse(s, CultureInfo.InvariantCulture);

    private static (double R, double G, double B, double A) Over((double R, double G, double B, double A) top, (double R, double G, double B, double A) bottom)
    {
        var a = top.A + bottom.A * (1 - top.A);
        if (a == 0) return (0, 0, 0, 0);
        return ((top.R * top.A + bottom.R * bottom.A * (1 - top.A)) / a,
                (top.G * top.A + bottom.G * bottom.A * (1 - top.A)) / a,
                (top.B * top.A + bottom.B * bottom.A * (1 - top.A)) / a, a);
    }

    private static double Luminance((double R, double G, double B, double A) c)
    {
        static double Channel(double v) => v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }

    [GeneratedRegex(@"^rgba?\(([^)]+)\)$")]
    private static partial Regex RgbPattern();

    [GeneratedRegex(@"^color\(srgb ([^)]+)\)$")]
    private static partial Regex ColorPattern();
}
