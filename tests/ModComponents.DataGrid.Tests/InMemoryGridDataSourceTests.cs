namespace ModComponents.DataGrid.Tests;

public class InMemoryGridDataSourceTests
{
    private static InMemoryGridDataSource<Lease> Source(IReadOnlyList<Lease>? rows = null) =>
        new(rows ?? TestData.Leases, TestData.Columns);

    private static GridViewState SortBy(string id, SortDirection dir = SortDirection.Ascending) =>
        new() { Sorts = [new GridSort(id, dir)] };

    private static async Task<int[]> Ids(InMemoryGridDataSource<Lease> s, GridViewState state, int start = 0, int count = 100) =>
        (await s.GetPageAsync(state, start, count)).Items.Select(l => l.Id).ToArray();

    [Test]
    public async Task With_no_sort_rows_keep_their_source_order()
    {
        Assert.That(await Ids(Source(), GridViewState.Empty), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
    }

    [Test]
    public async Task Sorts_text_ignoring_case()
    {
        // Acme, alpha LLC, Beta Corp, Delta Co, Gamma Inc
        Assert.That(await Ids(Source(), SortBy("tenant")), Is.EqualTo(new[] { 5, 2, 1, 4, 3 }));
    }

    [Test]
    public async Task Sorts_descending()
    {
        Assert.That(await Ids(Source(), SortBy("tenant", SortDirection.Descending)), Is.EqualTo(new[] { 3, 4, 1, 2, 5 }));
    }

    [Test]
    public async Task Equal_values_keep_their_source_order_both_ways()
    {
        // Rent 1200 is on rows 2 and 4.
        Assert.That(await Ids(Source(), SortBy("rent")), Is.EqualTo(new[] { 5, 2, 4, 1, 3 }));
        Assert.That(await Ids(Source(), SortBy("rent", SortDirection.Descending)), Is.EqualTo(new[] { 3, 1, 2, 4, 5 }));
    }

    [Test]
    public async Task Sorts_numbers_by_value_not_text()
    {
        var rows = new[] { new Lease(10, "x", 1, default, true), new Lease(9, "y", 1, default, true), new Lease(100, "z", 1, default, true) };
        Assert.That(await Ids(Source(rows), SortBy("id")), Is.EqualTo(new[] { 9, 10, 100 }));
    }

    [Test]
    public async Task Sorts_dates_and_booleans()
    {
        Assert.That(await Ids(Source(), SortBy("start")), Is.EqualTo(new[] { 4, 2, 1, 5, 3 }));
        Assert.That(await Ids(Source(), SortBy("active")), Is.EqualTo(new[] { 2, 5, 1, 3, 4 }));
    }

    [Test]
    public async Task Missing_values_sort_first_and_nan_does_not_break_the_sort()
    {
        // null, then NaN (double.CompareTo puts NaN lowest), then -1, 0.5, 2.5
        Assert.That(await Ids(Source(), SortBy("score")), Is.EqualTo(new[] { 2, 4, 5, 1, 3 }));
    }

    [Test]
    public async Task A_second_sort_key_breaks_ties()
    {
        var state = new GridViewState { Sorts = [new GridSort("rent", SortDirection.Ascending), new GridSort("tenant", SortDirection.Descending)] };
        Assert.That(await Ids(Source(), state), Is.EqualTo(new[] { 5, 4, 2, 1, 3 }));
    }

    [Test]
    public async Task A_sort_on_an_unknown_column_is_ignored()
    {
        Assert.That(await Ids(Source(), SortBy("gone")), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
    }

    [Test]
    public async Task Pages_are_windows_of_the_sorted_result_with_the_full_count()
    {
        var page = await Source().GetPageAsync(SortBy("tenant"), 1, 2);
        Assert.That(page.Items.Select(l => l.Id), Is.EqualTo(new[] { 2, 1 }));
        Assert.That(page.TotalCount, Is.EqualTo(5));
    }

    [TestCase(-5, 2, new[] { 1, 2 })]
    [TestCase(4, 10, new[] { 5 })]
    [TestCase(99, 3, new int[0])]
    [TestCase(0, 0, new int[0])]
    [TestCase(2, -1, new int[0])]
    public async Task Windows_outside_the_rows_are_clamped(int start, int count, int[] expected)
    {
        Assert.That(await Ids(Source(), GridViewState.Empty, start, count), Is.EqualTo(expected));
    }

    [Test]
    public async Task An_empty_source_gives_an_empty_page()
    {
        var page = await Source([]).GetPageAsync(GridViewState.Empty, 0, 10);
        Assert.That(page.Items, Is.Empty);
        Assert.That(page.TotalCount, Is.EqualTo(0));
    }

    [Test]
    public async Task The_cache_is_rebuilt_when_the_sort_changes_and_when_the_source_is_replaced()
    {
        var source = Source();
        Assert.That(await Ids(source, SortBy("tenant")), Is.EqualTo(new[] { 5, 2, 1, 4, 3 }));
        Assert.That(await Ids(source, SortBy("tenant", SortDirection.Descending)), Is.EqualTo(new[] { 3, 4, 1, 2, 5 }));

        source.SetSource([new Lease(7, "Zed", 1, default, true), new Lease(8, "Yan", 1, default, true)]);
        Assert.That(await Ids(source, SortBy("tenant", SortDirection.Descending)), Is.EqualTo(new[] { 7, 8 }));
    }

    [Test]
    public async Task The_cached_result_is_a_copy_of_the_source_so_changing_the_list_does_not_reorder_it()
    {
        var rows = new List<Lease>(TestData.Leases);
        var source = Source(rows);
        Assert.That(await Ids(source, SortBy("tenant")), Is.EqualTo(new[] { 5, 2, 1, 4, 3 }));

        rows.Clear(); // the app mutated its list; the grid keeps serving what it built until it is told to rebuild
        Assert.That(await Ids(source, SortBy("tenant")), Is.EqualTo(new[] { 5, 2, 1, 4, 3 }));

        source.SetSource(rows);
        Assert.That(await Ids(source, SortBy("tenant")), Is.Empty);
    }

    [Test]
    public async Task Each_page_is_its_own_list()
    {
        var source = Source();
        var a = (await source.GetPageAsync(GridViewState.Empty, 0, 5)).Items;
        var b = (await source.GetPageAsync(GridViewState.Empty, 0, 5)).Items;
        Assert.That(ReferenceEquals(a, b), Is.False);
    }

    [Test]
    public void A_cancelled_request_throws()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.That(async () => await Source().GetPageAsync(GridViewState.Empty, 0, 5, cts.Token), Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public void Duplicate_column_ids_are_rejected()
    {
        var dupes = new GridColumnDefinition<Lease>[]
        {
            new() { Id = "a", Title = "A", ValueSelector = l => l.Id },
            new() { Id = "a", Title = "B", ValueSelector = l => l.Tenant }
        };
        Assert.That(() => new InMemoryGridDataSource<Lease>(TestData.Leases, dupes), Throws.InvalidOperationException);
    }

    [Test]
    public async Task Fifty_thousand_rows_sort_quickly()
    {
        var rng = new Random(1);
        var rows = Enumerable.Range(0, 50_000).Select(i => new Lease(i, "T" + rng.Next(5000), rng.Next(100_000), DateTime.Today.AddDays(rng.Next(3000)), rng.Next(2) == 0)).ToList();
        var source = Source(rows);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await source.GetPageAsync(SortBy("tenant"), 0, 50);
        sw.Stop();
        Assert.That(sw.ElapsedMilliseconds, Is.LessThan(2000)); // generous: a shared CI box, and this is a smoke check not a benchmark
        TestContext.Out.WriteLine($"sort 50,000 rows by text: {sw.ElapsedMilliseconds} ms");
    }
}
