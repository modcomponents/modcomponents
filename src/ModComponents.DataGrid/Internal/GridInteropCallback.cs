using Microsoft.JSInterop;

namespace ModComponents.DataGrid.Internal;

/// <summary>
/// The target of the JavaScript module's callbacks. It is its own small class so the grid component does not
/// need public methods just for interop.
/// </summary>
internal sealed class GridInteropCallback(
    Action<double, bool> onMetricsChanged,
    Action<string, bool, bool, int> onKeyDown,
    Action<int, int> onCellClick)
{
    [JSInvokable]
    public void OnMetricsChanged(double height, bool coarse) => onMetricsChanged(height, coarse);

    [JSInvokable]
    public void OnKeyDown(string key, bool ctrl, bool shift, int pageRows) => onKeyDown(key, ctrl, shift, pageRows);

    [JSInvokable]
    public void OnCellClick(int row, int column) => onCellClick(row, column);
}
