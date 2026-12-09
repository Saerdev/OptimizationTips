// The dashboard keeps its own read model: one small row per order with just the fields the tiles
// need, kept up to date as events arrive. The domain model still decides what is allowed; the read
// model only records what happened, in the shape the dashboard reads.

public sealed class SalesDashboard
{
    struct OrderRow
    {
        public int Region;            // index into _regionNames
        public long TotalCents;
        public long RefundedCents;
        public bool Shipped;
    }

    readonly Dictionary<int, int> _regionOfCustomer = [];
    readonly List<string> _regionNames = [];
    readonly List<OrderRow> _rows = [];
    readonly Dictionary<int, int> _rowOfOrder = [];

    public SalesDashboard(IEnumerable<CustomerData> customers)
    {
        foreach (var c in customers)
        {
            int region = _regionNames.IndexOf(c.Region);
            if (region < 0) { region = _regionNames.Count; _regionNames.Add(c.Region); }
            _regionOfCustomer[c.Id] = region;
        }
    }

    // Called for every event, after the domain model has accepted it.
    public void When(DomainEvent e)
    {
        switch (e)
        {
            case OrderPlaced p:
                long total = 0;
                foreach (var line in p.Lines) total += line.Quantity * Cents(line.UnitPrice);
                _rowOfOrder[p.OrderId] = _rows.Count;
                _rows.Add(new OrderRow { Region = _regionOfCustomer[p.CustomerId], TotalCents = total });
                break;
            case OrderShipped s:
                CollectionsMarshal.AsSpan(_rows)[_rowOfOrder[s.OrderId]].Shipped = true;
                break;
            case OrderRefunded r:
                CollectionsMarshal.AsSpan(_rows)[_rowOfOrder[r.OrderId]].RefundedCents += Cents(r.Amount);
                break;
        }
    }

    // Still a scan per read, but over small structs in one array instead of the object graph.
    public Dashboard Read()
    {
        int regions = _regionNames.Count;
        var orders = new int[regions];
        var shipped = new int[regions];
        var revenue = new long[regions];
        var refunded = new long[regions];
        foreach (ref readonly var row in CollectionsMarshal.AsSpan(_rows))
        {
            orders[row.Region]++;
            if (row.Shipped) shipped[row.Region]++;
            revenue[row.Region] += row.TotalCents;
            refunded[row.Region] += row.RefundedCents;
        }

        var tiles = new List<RegionTile>();
        for (int i = 0; i < regions; i++)
        {
            if (orders[i] == 0) continue;
            tiles.Add(new RegionTile
            {
                Region = _regionNames[i],
                Orders = orders[i],
                Revenue = revenue[i] / 100m,
                Shipped = shipped[i],
                AwaitingShipment = orders[i] - shipped[i],
                Refunded = refunded[i] / 100m,
                NetRevenue = (revenue[i] - refunded[i]) / 100m,
            });
        }
        tiles.Sort((a, b) => string.CompareOrdinal(a.Region, b.Region));
        return new Dashboard(tiles);
    }

    static long Cents(decimal amount) => (long)(amount * 100);
}

// The service: events go to the domain model first, then to the read model.
public static class ShopService
{
    public static List<Dashboard> Run(Input input)
    {
        var book = new OrderBook(input.Customers);
        var dashboard = new SalesDashboard(input.Customers);
        var shown = new List<Dashboard>();

        foreach (var message in input.Messages)
        {
            if (message is DomainEvent e)
            {
                book.Apply(e);
                dashboard.When(e);
            }
            else if (message is DashboardRequested) shown.Add(dashboard.Read());
        }
        return shown;
    }
}
