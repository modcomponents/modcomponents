using ModComponents.DataGrid.Internal;

namespace ModComponents.DataGrid.Tests;

public class GridNavigationTests
{
    private static GridCell Go(GridCell from, string key, bool ctrl = false, int rows = 100, int columns = 5, int page = 10) =>
        GridNavigation.Move(from, key, ctrl, rows, columns, page);

    [Test]
    public void Arrow_keys_move_one_cell_and_stop_at_the_edges()
    {
        Assert.That(Go(new(3, 2), "ArrowDown"), Is.EqualTo(new GridCell(4, 2)));
        Assert.That(Go(new(3, 2), "ArrowUp"), Is.EqualTo(new GridCell(2, 2)));
        Assert.That(Go(new(3, 2), "ArrowRight"), Is.EqualTo(new GridCell(3, 3)));
        Assert.That(Go(new(3, 2), "ArrowLeft"), Is.EqualTo(new GridCell(3, 1)));

        Assert.That(Go(new(99, 4), "ArrowDown"), Is.EqualTo(new GridCell(99, 4)));
        Assert.That(Go(new(99, 4), "ArrowRight"), Is.EqualTo(new GridCell(99, 4)));
        Assert.That(Go(new(0, 0), "ArrowLeft"), Is.EqualTo(new GridCell(0, 0)));
    }

    [Test]
    public void The_header_is_the_row_above_the_first_data_row()
    {
        Assert.That(Go(new(0, 1), "ArrowUp"), Is.EqualTo(new GridCell(GridCell.HeaderRow, 1)));
        Assert.That(Go(new(GridCell.HeaderRow, 1), "ArrowUp"), Is.EqualTo(new GridCell(GridCell.HeaderRow, 1)));
        Assert.That(Go(new(GridCell.HeaderRow, 1), "ArrowDown"), Is.EqualTo(new GridCell(0, 1)));
    }

    [Test]
    public void Home_and_End_go_to_the_ends_of_the_row_and_with_ctrl_to_the_ends_of_the_grid()
    {
        Assert.That(Go(new(3, 2), "Home"), Is.EqualTo(new GridCell(3, 0)));
        Assert.That(Go(new(3, 2), "End"), Is.EqualTo(new GridCell(3, 4)));
        Assert.That(Go(new(3, 2), "Home", ctrl: true), Is.EqualTo(new GridCell(GridCell.HeaderRow, 0)));
        Assert.That(Go(new(3, 2), "End", ctrl: true), Is.EqualTo(new GridCell(99, 4)));
    }

    [Test]
    public void Page_keys_move_by_a_page_and_stop_at_the_first_and_last_data_row()
    {
        Assert.That(Go(new(5, 1), "PageDown"), Is.EqualTo(new GridCell(15, 1)));
        Assert.That(Go(new(95, 1), "PageDown"), Is.EqualTo(new GridCell(99, 1)));
        Assert.That(Go(new(25, 1), "PageUp"), Is.EqualTo(new GridCell(15, 1)));
        Assert.That(Go(new(5, 1), "PageUp"), Is.EqualTo(new GridCell(0, 1)));
        Assert.That(Go(new(GridCell.HeaderRow, 1), "PageUp"), Is.EqualTo(new GridCell(GridCell.HeaderRow, 1)));
        Assert.That(Go(new(GridCell.HeaderRow, 1), "PageDown"), Is.EqualTo(new GridCell(9, 1)));
    }

    [Test]
    public void A_page_is_at_least_one_row()
    {
        Assert.That(Go(new(5, 1), "PageDown", page: 0), Is.EqualTo(new GridCell(6, 1)));
    }

    [Test]
    public void With_no_rows_only_the_header_can_be_reached()
    {
        Assert.That(Go(new(GridCell.HeaderRow, 0), "ArrowDown", rows: 0), Is.EqualTo(new GridCell(GridCell.HeaderRow, 0)));
        Assert.That(Go(new(GridCell.HeaderRow, 0), "End", ctrl: true, rows: 0), Is.EqualTo(new GridCell(GridCell.HeaderRow, 4)));
    }

    [Test]
    public void With_no_columns_nothing_moves()
    {
        Assert.That(Go(new(2, 0), "ArrowDown", columns: 0), Is.EqualTo(new GridCell(2, 0)));
    }

    [Test]
    public void A_key_that_does_not_navigate_changes_nothing_and_a_stale_cell_is_clamped()
    {
        Assert.That(Go(new(3, 2), "a"), Is.EqualTo(new GridCell(3, 2)));
        Assert.That(Go(new(500, 9), "x"), Is.EqualTo(new GridCell(99, 4)));
    }

    [Test]
    public void Clamp_pulls_a_cell_back_inside_the_grid()
    {
        Assert.That(GridNavigation.Clamp(new(50, 8), 10, 3), Is.EqualTo(new GridCell(9, 2)));
        Assert.That(GridNavigation.Clamp(new(5, 1), 0, 3), Is.EqualTo(new GridCell(GridCell.HeaderRow, 1)));
        Assert.That(GridNavigation.Clamp(new(-7, -2), 10, 3), Is.EqualTo(new GridCell(GridCell.HeaderRow, 0)));
        Assert.That(GridNavigation.Clamp(new(2, 5), 10, 0), Is.EqualTo(new GridCell(2, 0)));
    }
}
