namespace WasmStandalone;

public sealed record Lease(
    int Id,
    string Tenant,
    string Property,
    string State,
    string Type,
    int SquareFeet,
    decimal MonthlyRent,
    double RentPerSqFt,
    DateTime Start,
    DateTime? End,
    bool Active,
    double? Escalation)
{
    private static readonly string[] Tenants = ["Verizon Wireless", "AT&T Mobility", "T-Mobile USA", "Crown Castle", "American Tower", "SBA Communications", "Dish Wireless", "Lumen", "Cellco Partnership", "Vertical Bridge", "Zayo Group", "Uniti Towers"];
    private static readonly string[] States = ["CA", "TX", "FL", "NY", "WA", "AZ", "GA", "OH", "CO", "NC", "IL", "MI"];
    private static readonly string[] Types = ["Rooftop", "Ground", "Tower", "Billboard", "Solar", "Easement"];

    public static List<Lease> Generate(int count, int seed = 42)
    {
        var rng = new Random(seed);
        var rows = new List<Lease>(count);
        for (var i = 1; i <= count; i++)
        {
            var sqft = rng.Next(100, 12_000);
            var psf = Math.Round(rng.NextDouble() * 40 + 2, 2);
            var rent = Math.Round((decimal)(sqft * psf / 12), 2);
            var start = new DateTime(2005, 1, 1).AddDays(rng.Next(0, 7_000));
            DateTime? end = rng.Next(10) == 0 ? null : start.AddYears(rng.Next(5, 40));
            rows.Add(new Lease(
                i,
                Tenants[rng.Next(Tenants.Length)],
                $"{rng.Next(100, 9999)} {(rng.Next(2) == 0 ? "Main St" : "Industrial Way")}",
                States[rng.Next(States.Length)],
                Types[rng.Next(Types.Length)],
                sqft,
                rent,
                psf,
                start,
                end,
                rng.Next(8) != 0,
                rng.Next(4) == 0 ? null : Math.Round(rng.NextDouble() * 0.04, 4)));
        }

        return rows;
    }
}
