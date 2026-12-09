// The operations dashboard asks the domain model. There is one source of truth (the orders), so
// the numbers can never drift from it, and a new tile is one more line in the query.

public sealed class SalesDashboard
{
    readonly OrderBook _book;

    public SalesDashboard(OrderBook book) => _book = book;

    public Dashboard Read() => new(_book.Orders
        .GroupBy(o => o.Customer.Region)
        .OrderBy(g => g.Key, StringComparer.Ordinal)
        .Select(g =>
        {
            decimal revenue = g.Sum(o => o.Total);
            decimal refunded = g.Sum(o => o.Refunded);
            int shipped = g.Count(o => o.Status == OrderStatus.Shipped);
            int refundedOrders = g.Count(o => o.Refunds.Count > 0);
            return new RegionTile
            {
                Region = g.Key,
                Orders = g.Count(),
                Revenue = revenue,
                Shipped = shipped,
                AwaitingShipment = g.Count(o => o.Status == OrderStatus.Placed),
                Refunded = refunded,
                NetRevenue = revenue - refunded,
                RefundRatePercent = shipped == 0 ? 0 : Math.Round(100m * refundedOrders / shipped, 1),
            };
        })
        .ToList());
}

// The service: events go to the domain model, dashboard requests are answered as they arrive.
public static class ShopService
{
    public static List<Dashboard> Run(Input input)
    {
        var book = new OrderBook(input.Customers);
        var dashboard = new SalesDashboard(book);
        var shown = new List<Dashboard>();

        foreach (var message in input.Messages)
        {
            if (message is DomainEvent e) book.Apply(e);
            else if (message is DashboardRequested) shown.Add(dashboard.Read());
        }
        return shown;
    }
}
