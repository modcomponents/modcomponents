using System.Globalization;
using ModComponents.DataGrid.Internal;

namespace ModComponents.DataGrid.Tests;

public class GridCellFormatterTests
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de-DE");

    private static GridColumnDefinition<Lease> Col(GridColumnType type = GridColumnType.Text, string? format = null,
        GridTextAlignment text = GridTextAlignment.Auto, GridTextAlignment caption = GridTextAlignment.Auto) =>
        new() { Id = "x", Title = "X", ValueSelector = _ => null, Type = type, Format = format, TextAlignment = text, CaptionAlignment = caption };

    [Test]
    public void Null_shows_as_nothing() => Assert.That(GridCellFormatter.Format(Col(), null, En), Is.EqualTo(""));

    [Test]
    public void A_format_string_applies_in_the_given_culture()
    {
        Assert.That(GridCellFormatter.Format(Col(GridColumnType.Number, "N2"), 1234.5m, En), Is.EqualTo("1,234.50"));
        Assert.That(GridCellFormatter.Format(Col(GridColumnType.Number, "N2"), 1234.5m, De), Is.EqualTo("1.234,50"));
    }

    [Test]
    public void A_date_column_has_no_time_of_day_by_default()
    {
        var when = new DateTime(2026, 12, 18, 14, 30, 0);
        Assert.That(GridCellFormatter.Format(Col(GridColumnType.Date), when, En), Is.EqualTo("12/18/2026"));
        Assert.That(GridCellFormatter.Format(Col(GridColumnType.Date), new DateOnly(2026, 12, 18), En), Is.EqualTo("12/18/2026"));
        Assert.That(GridCellFormatter.Format(Col(GridColumnType.Date, "yyyy-MM-dd HH:mm"), when, En), Is.EqualTo("2026-12-18 14:30"));
    }

    [Test]
    public void A_format_string_is_ignored_for_values_that_cannot_be_formatted()
    {
        Assert.That(GridCellFormatter.Format(Col(GridColumnType.Text, "N2"), "hello", En), Is.EqualTo("hello"));
    }

    [Test]
    public void Booleans_show_their_text()
    {
        Assert.That(GridCellFormatter.Format(Col(GridColumnType.Boolean), true, En), Is.EqualTo("True"));
    }

    [Test]
    public void Numbers_align_right_by_default_and_everything_else_left()
    {
        Assert.That(GridCellFormatter.ResolveTextAlignment(Col(GridColumnType.Number)), Is.EqualTo(GridTextAlignment.Right));
        Assert.That(GridCellFormatter.ResolveTextAlignment(Col(GridColumnType.Text)), Is.EqualTo(GridTextAlignment.Left));
        Assert.That(GridCellFormatter.ResolveTextAlignment(Col(GridColumnType.Number, text: GridTextAlignment.Center)), Is.EqualTo(GridTextAlignment.Center));
    }

    [Test]
    public void The_caption_follows_the_text_unless_told_otherwise()
    {
        Assert.That(GridCellFormatter.ResolveCaptionAlignment(Col(GridColumnType.Number)), Is.EqualTo(GridTextAlignment.Right));
        Assert.That(GridCellFormatter.ResolveCaptionAlignment(Col(GridColumnType.Number, caption: GridTextAlignment.Left)), Is.EqualTo(GridTextAlignment.Left));
    }
}
