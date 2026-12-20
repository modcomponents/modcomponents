using ModComponents.DataGrid.Internal;

namespace ModComponents.DataGrid.Tests;

public class GridSortCycleTests
{
    [Test]
    public void A_column_cycles_ascending_then_descending_then_none()
    {
        var s = GridSortCycle.Next(GridViewState.Empty, "a");
        Assert.That(s.Sorts, Is.EqualTo(new[] { new GridSort("a", SortDirection.Ascending) }));
        s = GridSortCycle.Next(s, "a");
        Assert.That(s.Sorts, Is.EqualTo(new[] { new GridSort("a", SortDirection.Descending) }));
        s = GridSortCycle.Next(s, "a");
        Assert.That(s.Sorts, Is.Empty);
    }

    [Test]
    public void Sorting_another_column_replaces_the_first()
    {
        var s = GridSortCycle.Next(GridViewState.Empty, "a");
        s = GridSortCycle.Next(s, "b");
        Assert.That(s.Sorts, Is.EqualTo(new[] { new GridSort("b", SortDirection.Ascending) }));
    }

    [Test]
    public void A_plain_click_on_a_column_in_a_multi_sort_leaves_that_column_alone()
    {
        var multi = new GridViewState { Sorts = [new("a", SortDirection.Ascending), new("b", SortDirection.Descending)] };
        Assert.That(GridSortCycle.Next(multi, "b").Sorts, Is.Empty); // b was descending, so it cycles to none
        Assert.That(GridSortCycle.Next(multi, "a").Sorts, Is.EqualTo(new[] { new GridSort("a", SortDirection.Descending) }));
        Assert.That(GridSortCycle.Next(multi, "c").Sorts, Is.EqualTo(new[] { new GridSort("c", SortDirection.Ascending) }));
    }

    [Test]
    public void An_additive_click_adds_the_column_after_the_ones_already_sorted()
    {
        var s = GridSortCycle.Next(GridViewState.Empty, "a");
        s = GridSortCycle.Next(s, "b", additive: true);
        s = GridSortCycle.Next(s, "c", additive: true);
        Assert.That(s.Sorts, Is.EqualTo(new[]
        {
            new GridSort("a", SortDirection.Ascending),
            new GridSort("b", SortDirection.Ascending),
            new GridSort("c", SortDirection.Ascending)
        }));
    }

    [Test]
    public void An_additive_click_cycles_a_column_in_place_and_removes_it_after_descending()
    {
        var s = new GridViewState { Sorts = [new("a", SortDirection.Ascending), new("b", SortDirection.Ascending), new("c", SortDirection.Ascending)] };

        s = GridSortCycle.Next(s, "b", additive: true);
        Assert.That(s.Sorts.Select(x => (x.ColumnId, x.Direction)), Is.EqualTo(new[] { ("a", SortDirection.Ascending), ("b", SortDirection.Descending), ("c", SortDirection.Ascending) }));

        s = GridSortCycle.Next(s, "b", additive: true);
        Assert.That(s.Sorts.Select(x => x.ColumnId), Is.EqualTo(new[] { "a", "c" }));
    }

    [Test]
    public void An_additive_click_on_the_only_sorted_column_still_cycles_it()
    {
        var s = GridSortCycle.Next(GridViewState.Empty, "a", additive: true);
        Assert.That(s.Sorts, Is.EqualTo(new[] { new GridSort("a", SortDirection.Ascending) }));
        s = GridSortCycle.Next(s, "a", additive: true);
        s = GridSortCycle.Next(s, "a", additive: true);
        Assert.That(s.Sorts, Is.Empty);
    }

    [Test]
    public void Priority_counts_from_one_and_is_zero_for_a_column_that_is_not_sorted()
    {
        GridSort[] sorts = [new("a", SortDirection.Ascending), new("b", SortDirection.Descending)];
        Assert.That(GridSortCycle.Priority(sorts, "a"), Is.EqualTo(1));
        Assert.That(GridSortCycle.Priority(sorts, "b"), Is.EqualTo(2));
        Assert.That(GridSortCycle.Priority(sorts, "z"), Is.EqualTo(0));
    }

    [Test]
    public void The_rest_of_the_view_state_is_kept()
    {
        var start = new GridViewState { Columns = ["a", "b"] };
        Assert.That(GridSortCycle.Next(start, "a").Columns, Is.EqualTo(new[] { "a", "b" }));
    }

    [Test]
    public void Same_sorts_compares_by_value()
    {
        Assert.That(GridSortCycle.SameSorts([new GridSort("a", SortDirection.Ascending)], [new GridSort("a", SortDirection.Ascending)]), Is.True);
        Assert.That(GridSortCycle.SameSorts([new GridSort("a", SortDirection.Ascending)], [new GridSort("a", SortDirection.Descending)]), Is.False);
        Assert.That(GridSortCycle.SameSorts([], []), Is.True);
    }
}
