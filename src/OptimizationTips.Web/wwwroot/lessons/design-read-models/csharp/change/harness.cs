// Change request: the dashboard gets a refund-rate tile per region (RegionTile.RefundRatePercent).
// Everything else is the same as the lesson's harness.
//
// The harness replays a day of the shop: domain events (orders placed, shipped, refunded) in the
// order they happened, with the operations dashboard being refreshed in between. It's identical
// for every level, so the timings compare like with like. Setup is not timed; Execute is.

// ---------------------------------------------------------------- the message stream

public abstract record Message(DateTime At);

// Things that happened. The domain model applies them; nothing else may change an order.
public abstract record DomainEvent(DateTime At) : Message(At);
public sealed record OrderPlaced(int OrderId, int CustomerId, OrderLineData[] Lines, DateTime At) : DomainEvent(At);
public sealed record OrderShipped(int OrderId, DateTime At) : DomainEvent(At);
public sealed record OrderRefunded(int OrderId, decimal Amount, string Reason, DateTime At) : DomainEvent(At);

// Someone opened (or auto-refreshed) the operations dashboard: a read.
public sealed record DashboardRequested(DateTime At) : Message(At);

public sealed record OrderLineData(string Sku, int Quantity, decimal UnitPrice);
public sealed record CustomerData(int Id, string Name, string Region);

public sealed record Input(List<CustomerData> Customers, List<Message> Messages);

// ---------------------------------------------------------------- what the dashboard shows

// One tile per region that has orders, sorted by region name (ordinal).
public sealed class RegionTile
{
    public string Region { get; init; }
    public int Orders { get; init; }
    public decimal Revenue { get; init; }           // sum of order totals
    public int Shipped { get; init; }
    public int AwaitingShipment { get; init; }
    public decimal Refunded { get; init; }          // sum of refunds
    public decimal NetRevenue { get; init; }        // Revenue - Refunded

    // New: the share of the region's shipped orders that got at least one refund, in percent,
    // rounded to one decimal: Shipped == 0 ? 0 : Math.Round(100m * refundedOrders / Shipped, 1)
    public decimal RefundRatePercent { get; init; }
}

public sealed record Dashboard(List<RegionTile> Regions);

public static class Harness
{
    static readonly string[] Regions = ["Benelux", "France", "Germany", "Iberia", "Italy", "Nordics", "Poland", "United Kingdom"];

    // size = orders placed during the replay. About 1.9 events per order (placed, mostly shipped,
    // sometimes refunded), and the dashboard is refreshed after every 40 events.
    public static Input Setup(int size)
    {
        var random = new Random(42);
        var start = new DateTime(2025, 11, 28); // Black Friday

        var customers = new List<CustomerData>();
        for (int i = 1; i <= Math.Max(50, size / 4); i++)
            customers.Add(new CustomerData(i, $"Customer {i}", Regions[Math.Min(random.Next(8), random.Next(8))]));

        // (minute, tie-breaker, event): sorting puts every event in time order.
        var events = new List<(int Minute, int Seq, DomainEvent Event)>();
        int minutes = 7 * 24 * 60;
        for (int id = 1; id <= size; id++)
        {
            int placedAt = random.Next(minutes);
            var lines = new OrderLineData[1 + random.Next(4)];
            decimal total = 0;
            for (int l = 0; l < lines.Length; l++)
            {
                lines[l] = new OrderLineData($"SKU-{random.Next(1, 2000):D5}", random.Next(4) == 0 ? 2 : 1, random.Next(299, 40_000) / 100m);
                total += lines[l].Quantity * lines[l].UnitPrice;
            }
            int customer = random.Next(customers.Count) + 1;
            events.Add((placedAt, events.Count, new OrderPlaced(id, customer, lines, start.AddMinutes(placedAt))));

            if (random.Next(10) == 0) continue; // still waiting for stock
            int shippedAt = placedAt + random.Next(60, 3 * 24 * 60);
            events.Add((shippedAt, events.Count, new OrderShipped(id, start.AddMinutes(shippedAt))));

            if (random.Next(8) != 0) continue;
            decimal first = random.Next(3) == 0 ? total : Math.Round(total * random.Next(10, 60) / 100m, 2);
            int refundAt = shippedAt + random.Next(30, 24 * 60);
            events.Add((refundAt, events.Count, new OrderRefunded(id, first, "Damaged in transit", start.AddMinutes(refundAt))));
            if (first < total && random.Next(3) == 0)
            {
                int secondAt = refundAt + random.Next(30, 24 * 60);
                events.Add((secondAt, events.Count, new OrderRefunded(id, total - first, "Returned", start.AddMinutes(secondAt))));
            }
        }
        events.Sort((a, b) => a.Minute != b.Minute ? a.Minute.CompareTo(b.Minute) : a.Seq.CompareTo(b.Seq));

        var messages = new List<Message>(events.Count + events.Count / 40 + 1);
        for (int i = 0; i < events.Count; i++)
        {
            messages.Add(events[i].Event);
            if (i % 40 == 39) messages.Add(new DashboardRequested(events[i].Event.At));
        }
        messages.Add(new DashboardRequested(start.AddMinutes(minutes * 2)));
        return new Input(customers, messages);
    }

    public static List<Dashboard> Execute(Input input) => ShopService.Run(input);

    public static string Describe(List<Dashboard> dashboards)
    {
        decimal checksum = 0;
        for (int d = 0; d < dashboards.Count; d++)
            foreach (var t in dashboards[d].Regions)
                checksum += (t.Revenue + t.Refunded * 3 + t.NetRevenue + t.Orders * 7 + t.Shipped * 11 + t.AwaitingShipment * 13 + t.RefundRatePercent * 17) * (d % 7 + 1);

        var last = dashboards[^1].Regions;
        var top = last[0];
        return $"{dashboards.Count} dashboards; at the end: {last.Count} regions, {last.Sum(t => t.Orders)} orders, " +
               $"revenue {last.Sum(t => t.Revenue):F2}, refunded {last.Sum(t => t.Refunded):F2}, " +
               $"{top.Region}: {top.Shipped} shipped / {top.AwaitingShipment} waiting / {top.RefundRatePercent:F1}% refunded; checksum {checksum:F2}";
    }
}
