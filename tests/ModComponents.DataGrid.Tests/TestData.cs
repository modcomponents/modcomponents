using ModComponents.DataGrid;

namespace ModComponents.DataGrid.Tests;

public sealed record Lease(int Id, string Tenant, decimal Rent, DateTime Start, bool Active, double? Score = null);

internal static class TestData
{
    public static IReadOnlyList<GridColumnDefinition<Lease>> Columns { get; } =
    [
        new() { Id = "id", Title = "Id", Type = GridColumnType.Number, ValueSelector = l => l.Id, Width = 60 },
        new() { Id = "tenant", Title = "Tenant", ValueSelector = l => l.Tenant },
        new() { Id = "rent", Title = "Rent", Type = GridColumnType.Number, Format = "N2", ValueSelector = l => l.Rent },
        new() { Id = "start", Title = "Start", Type = GridColumnType.Date, ValueSelector = l => l.Start },
        new() { Id = "active", Title = "Active", Type = GridColumnType.Boolean, ValueSelector = l => l.Active },
        new() { Id = "score", Title = "Score", Type = GridColumnType.Number, ValueSelector = l => l.Score }
    ];

    public static List<Lease> Leases { get; } =
    [
        new(1, "Beta Corp", 2500.5m, new DateTime(2024, 3, 1), true, 0.5),
        new(2, "alpha LLC", 1200m, new DateTime(2023, 1, 15), false, null),
        new(3, "Gamma Inc", 9999.99m, new DateTime(2025, 6, 30), true, 2.5),
        new(4, "Delta Co", 1200m, new DateTime(2022, 12, 1), true, double.NaN),
        new(5, "Acme", 300m, new DateTime(2024, 3, 1), false, -1)
    ];
}
