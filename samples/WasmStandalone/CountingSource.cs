using ModComponents.DataGrid;

namespace WasmStandalone;

/// <summary>What the sample's data source does when asked for rows. Lets the sample show the grid's empty, slow and failed states.</summary>
public enum SourceMode { Normal, Empty, Slow, Failing }

/// <summary>
/// Wraps a data source and counts the calls the grid makes, to show that scrolling and sorting ask for windows only.
/// It can also answer with no rows, slowly, or by throwing.
/// </summary>
public sealed class CountingSource(IGridDataSource<Lease> inner) : IGridDataSource<Lease>
{
    public int Calls { get; private set; }

    public SourceMode Mode { get; set; }

    public async ValueTask<GridPage<Lease>> GetPageAsync(GridViewState viewState, int startIndex, int count, CancellationToken cancellationToken = default)
    {
        Calls++;
        switch (Mode)
        {
            case SourceMode.Empty:
                return new GridPage<Lease>([], 0);
            case SourceMode.Failing:
                throw new InvalidOperationException("The sample's data source is set to fail.");
            case SourceMode.Slow:
                await Task.Delay(1500, cancellationToken);
                break;
        }

        return await inner.GetPageAsync(viewState, startIndex, count, cancellationToken);
    }
}
