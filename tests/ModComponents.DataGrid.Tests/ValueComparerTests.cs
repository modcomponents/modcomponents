using ModComponents.DataGrid.Internal;

namespace ModComponents.DataGrid.Tests;

public class ValueComparerTests
{
    private static int Compare(object? x, object? y) => Math.Sign(ValueComparer.Instance.Compare(x, y));

    [Test]
    public void Nulls_come_before_everything_and_equal_each_other()
    {
        Assert.That(Compare(null, null), Is.EqualTo(0));
        Assert.That(Compare(null, 0), Is.EqualTo(-1));
        Assert.That(Compare("", null), Is.EqualTo(1));
    }

    [Test]
    public void Strings_compare_without_regard_to_case()
    {
        Assert.That(Compare("alpha", "BETA"), Is.EqualTo(-1));
        Assert.That(Compare("Alpha", "alpha"), Is.EqualTo(0));
        Assert.That(Compare("b", "A"), Is.EqualTo(1));
    }

    [Test]
    public void Numbers_of_different_types_compare_by_value()
    {
        Assert.That(Compare(2, 2.5m), Is.EqualTo(-1));
        Assert.That(Compare(3L, 3), Is.EqualTo(0));
        Assert.That(Compare(2.5, 2), Is.EqualTo(1));
        Assert.That(Compare(ulong.MaxValue, 1), Is.EqualTo(1));
    }

    [Test]
    public void Floating_point_edge_values_do_not_throw()
    {
        Assert.That(() => Compare(double.NaN, 1m), Throws.Nothing);
        Assert.That(Compare(double.PositiveInfinity, 1), Is.EqualTo(1));
        Assert.That(Compare(1e300, 5), Is.EqualTo(1));
    }

    [Test]
    public void Dates_of_different_types_compare_with_each_other()
    {
        var local = new DateTime(2024, 5, 1, 0, 0, 0, DateTimeKind.Local);
        Assert.That(Compare(local, new DateTimeOffset(local)), Is.EqualTo(0));
        Assert.That(Compare(new DateOnly(2024, 5, 1), new DateTime(2024, 5, 2)), Is.EqualTo(-1));
    }

    [Test]
    public void Booleans_order_false_before_true()
    {
        Assert.That(Compare(false, true), Is.EqualTo(-1));
    }

    [Test]
    public void Unrelated_types_fall_back_to_their_text()
    {
        Assert.That(Compare("10", 9), Is.EqualTo(-1)); // "10" < "9" as text
    }
}
