using ModComponents.DataGrid.Internal;

namespace ModComponents.DataGrid.Tests;

public class GridColumnLayoutTests
{
    private static GridColumnDefinition<Lease> Col(string id, bool visible = true, int? index = null, double width = 100, double min = 50) =>
        new() { Id = id, Title = id, ValueSelector = _ => null, Visible = visible, VisibleIndex = index, Width = width, MinWidth = min };

    private static string[] Ids(IReadOnlyList<GridColumnDefinition<Lease>> cols) => cols.Select(c => c.Id).ToArray();

    [Test]
    public void With_no_view_state_list_the_visible_columns_show_in_definition_order()
    {
        var cols = new[] { Col("a"), Col("b", visible: false), Col("c") };
        Assert.That(Ids(GridColumnLayout.Resolve(cols, GridViewState.Empty)), Is.EqualTo(new[] { "a", "c" }));
    }

    [Test]
    public void Visible_index_puts_columns_first_and_the_rest_keep_their_order()
    {
        var cols = new[] { Col("a"), Col("b", index: 1), Col("c", index: 0), Col("d") };
        Assert.That(Ids(GridColumnLayout.Resolve(cols, GridViewState.Empty)), Is.EqualTo(new[] { "c", "b", "a", "d" }));
    }

    [Test]
    public void A_view_state_list_decides_which_columns_show_and_in_what_order()
    {
        var cols = new[] { Col("a"), Col("b", visible: false), Col("c") };
        var state = new GridViewState { Columns = ["c", "b"] };
        Assert.That(Ids(GridColumnLayout.Resolve(cols, state)), Is.EqualTo(new[] { "c", "b" }));
    }

    [Test]
    public void Unknown_and_repeated_ids_in_the_view_state_are_ignored()
    {
        var cols = new[] { Col("a"), Col("b") };
        var state = new GridViewState { Columns = ["b", "gone", "b", "a"] };
        Assert.That(Ids(GridColumnLayout.Resolve(cols, state)), Is.EqualTo(new[] { "b", "a" }));
    }

    [Test]
    public void An_empty_view_state_list_shows_no_columns()
    {
        Assert.That(GridColumnLayout.Resolve(new[] { Col("a") }, new GridViewState { Columns = [] }), Is.Empty);
    }

    [Test]
    public void A_column_is_never_drawn_narrower_than_its_minimum_width()
    {
        var cols = new[] { Col("a", width: 30, min: 80), Col("b", width: 120, min: 50) };
        Assert.That(GridColumnLayout.TotalWidth(cols), Is.EqualTo(200));
    }

    [Test]
    public void Duplicate_ids_are_rejected()
    {
        Assert.That(() => GridColumnLayout.EnsureUniqueIds(new[] { Col("a"), Col("a") }), Throws.InvalidOperationException);
        Assert.That(() => GridColumnLayout.EnsureUniqueIds(new[] { Col("a"), Col("b") }), Throws.Nothing);
    }
}
