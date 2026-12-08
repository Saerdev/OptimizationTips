// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public enum OrderStatus { Pending, Paid, Shipped, Refunded, Cancelled }

// One row of the in-memory order cache, the way the ORM hands it back.
// The dashboard only ever looks at Region, Status, CreatedAt and Amount.
public sealed class Order
{
    public int Id { get; init; }
    public string OrderNumber { get; init; } = "";
    public string CustomerName { get; init; } = "";
    public string Region { get; init; } = "";
    public OrderStatus Status { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? ShippedAt { get; init; }
    public decimal Amount { get; init; }      // order total in dollars, 2 decimal places
    public decimal Tax { get; init; }
    public string Currency { get; init; } = "USD";
    public string ShippingCity { get; init; } = "";
    public int ItemCount { get; init; }
}

// One tile on the dashboard: revenue from the orders created in [From, To) that match.
// Region == null means every region; Status == null means every status.
// ByMonth tiles show a bar per month (From and To are always the 1st of a month).
public sealed record Tile(string Title, string Region, OrderStatus? Status, DateTime From, DateTime To, bool ByMonth)
{
    public int MonthCount => (To.Year - From.Year) * 12 + To.Month - From.Month;
}

// Total for the tile, plus one amount per month for ByMonth tiles (an empty array otherwise).
public sealed record TileResult(string Title, decimal Total, decimal[] Months);

public sealed record Input(List<Order> Orders, List<Tile> Tiles);

public static class Dashboard
{
    public static readonly string[] Regions =
    [
        "North America", "South America", "Western Europe", "Eastern Europe",
        "Middle East", "Africa", "Asia Pacific", "Oceania",
    ];

    // The cache holds three years of orders (other screens need them), 2023-01-01 up to Today.
    public static readonly DateTime FirstDay = new(2023, 1, 1);
    public static readonly DateTime Today = new(2026, 1, 1);
}

public static class Harness
{
    // size = number of orders in the cache, spread over three years. The overview page shows
    // 9 dashboards of 36 tiles (324 tiles), and none of them looks back further than 12 months.
    public static Input Setup(int size)
    {
        var random = new Random(42);
        string[] cities = ["Springfield", "Riverside", "Fairview", "Franklin", "Greenville", "Bristol", "Clinton", "Salem"];
        var customers = new string[20_000];
        for (int i = 0; i < customers.Length; i++) customers[i] = $"Customer #{i + 1}";
        int days = (Dashboard.Today - Dashboard.FirstDay).Days;

        // The cache is filled channel by channel (web shop, marketplace, stores, ...) and then
        // sorted by Id, so orders that are neighbours in the list were allocated far apart on the heap.
        var ids = new int[size];
        for (int i = 0; i < size; i++) ids[i] = i + 1;
        for (int i = size - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (ids[i], ids[j]) = (ids[j], ids[i]);
        }

        var byId = new Order[size];
        for (int i = 0; i < size; i++)
        {
            int id = ids[i];
            var createdAt = Dashboard.FirstDay.AddDays(random.Next(days)).AddSeconds(random.Next(86_400));
            int roll = random.Next(100);
            var status = roll < 5 ? OrderStatus.Pending
                : roll < 25 ? OrderStatus.Paid
                : roll < 85 ? OrderStatus.Shipped
                : roll < 93 ? OrderStatus.Refunded
                : OrderStatus.Cancelled;
            decimal amount = random.Next(500, 200_000) / 100m; // $5.00 to $1,999.99

            byId[id - 1] = new Order
            {
                Id = id,
                OrderNumber = $"ORD-{id:D7}",
                CustomerName = customers[random.Next(customers.Length)],
                Region = Dashboard.Regions[Math.Min(random.Next(8), random.Next(8))], // busier regions first
                Status = status,
                CreatedAt = createdAt,
                ShippedAt = status == OrderStatus.Shipped ? createdAt.AddDays(random.Next(1, 6)) : null,
                Amount = amount,
                Tax = Math.Round(amount * 0.08m, 2),
                ShippingCity = cities[random.Next(cities.Length)],
                ItemCount = random.Next(1, 8),
            };
        }

        return new Input([.. byId], BuildTiles());
    }

    // One dashboard per regional manager plus one for the VP of sales (all regions): 9 dashboards.
    // Each has 36 tiles: every status (and "all orders") over 6 periods. 324 tiles in total.
    static List<Tile> BuildTiles()
    {
        var today = Dashboard.Today;
        var tiles = new List<Tile>();
        var statuses = new List<OrderStatus?> { null };
        foreach (var status in Enum.GetValues<OrderStatus>()) statuses.Add(status);

        foreach (var region in Dashboard.Regions.Append(null))
        {
            foreach (var status in statuses)
            {
                string name = $"{region ?? "All regions"}: {status?.ToString() ?? "all orders"}";
                tiles.Add(new Tile($"{name}, last 7 days", region, status, today.AddDays(-7), today, false));
                tiles.Add(new Tile($"{name}, last 30 days", region, status, today.AddDays(-30), today, false));
                tiles.Add(new Tile($"{name}, last 90 days", region, status, today.AddDays(-90), today, false));
                tiles.Add(new Tile($"{name}, last 180 days", region, status, today.AddDays(-180), today, false));
                tiles.Add(new Tile($"{name}, last 12 months", region, status, today.AddMonths(-12), today, false));
                tiles.Add(new Tile($"{name}, by month", region, status, today.AddMonths(-12), today, true));
            }
        }
        return tiles;
    }

    public static List<TileResult> Execute(Input input) =>
        Solution.BuildDashboard(input.Orders, input.Tiles);

    public static string Describe(List<TileResult> results)
    {
        decimal sumOfTiles = 0, checksum = 0;
        int bars = 0;
        for (int i = 0; i < results.Count; i++)
        {
            var r = results[i];
            sumOfTiles += r.Total;
            checksum += r.Total * (i % 7 + 1);
            for (int m = 0; m < r.Months.Length; m++)
                checksum += r.Months[m] * (m % 5 + 1);
            bars += r.Months.Length;
        }
        return $"{results.Count} tiles, {bars} monthly bars, sum of tiles {sumOfTiles:F2}, " +
               $"\"{results[0].Title}\" = {results[0].Total:F2}, checksum {checksum:F2}";
    }
}
