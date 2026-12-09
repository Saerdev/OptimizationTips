// The read model is the dashboard itself: running totals per region, updated by each event.
// A read copies eight small rows. The only per-order state left is which region an order belongs
// to, because "shipped" and "refunded" events don't say.

public sealed class SalesDashboard
{
    struct RegionTotals
    {
        public int Orders, Shipped, RefundedOrders;
        public long RevenueCents, RefundedCents;
    }

    readonly Dictionary<int, int> _regionOfCustomer = [];
    readonly List<string> _regionNames = [];
    readonly RegionTotals[] _totals;
    readonly Dictionary<int, int> _regionOfOrder = [];
    readonly HashSet<int> _refundedOrders = []; // an order's second refund mustn't count it twice
    readonly int[] _sortedRegions; // region indexes in name order, for the tiles

    public SalesDashboard(IEnumerable<CustomerData> customers)
    {
        foreach (var c in customers)
        {
            int region = _regionNames.IndexOf(c.Region);
            if (region < 0) { region = _regionNames.Count; _regionNames.Add(c.Region); }
            _regionOfCustomer[c.Id] = region;
        }
        _totals = new RegionTotals[_regionNames.Count];
        _sortedRegions = [.. Enumerable.Range(0, _regionNames.Count).OrderBy(i => _regionNames[i], StringComparer.Ordinal)];
    }

    // Called for every event, after the domain model has accepted it.
    public void When(DomainEvent e)
    {
        switch (e)
        {
            case OrderPlaced p:
            {
                int region = _regionOfCustomer[p.CustomerId];
                _regionOfOrder[p.OrderId] = region;
                long total = 0;
                foreach (var line in p.Lines) total += line.Quantity * Cents(line.UnitPrice);
                ref var t = ref _totals[region];
                t.Orders++;
                t.RevenueCents += total;
                break;
            }
            case OrderShipped s:
                _totals[_regionOfOrder[s.OrderId]].Shipped++;
                break;
            case OrderRefunded r:
            {
                ref var t = ref _totals[_regionOfOrder[r.OrderId]];
                t.RefundedCents += Cents(r.Amount);
                if (_refundedOrders.Add(r.OrderId)) t.RefundedOrders++;
                break;
            }
        }
    }

    // O(regions): no orders are visited.
    public Dashboard Read()
    {
        var tiles = new List<RegionTile>(_totals.Length);
        foreach (int i in _sortedRegions)
        {
            ref readonly var t = ref _totals[i];
            if (t.Orders == 0) continue;
            tiles.Add(new RegionTile
            {
                Region = _regionNames[i],
                Orders = t.Orders,
                Revenue = t.RevenueCents / 100m,
                Shipped = t.Shipped,
                AwaitingShipment = t.Orders - t.Shipped,
                Refunded = t.RefundedCents / 100m,
                NetRevenue = (t.RevenueCents - t.RefundedCents) / 100m,
                RefundRatePercent = t.Shipped == 0 ? 0 : Math.Round(100m * t.RefundedOrders / t.Shipped, 1),
            });
        }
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
