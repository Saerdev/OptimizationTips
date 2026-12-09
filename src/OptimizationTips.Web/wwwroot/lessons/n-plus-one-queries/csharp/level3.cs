public static class Solution
{
    public static List<OrderSummary> DailySalesReport(Database db, DateOnly day)
    {
        // Three set-based queries: ask for everything by the same condition as the orders themselves.
        var orders = db.OrdersPlacedOn(day);
        var customers = db.CustomersWithOrdersPlacedOn(day).ToDictionary(c => c.Id);
        var lines = db.LinesForOrdersPlacedOn(day);

        // Join in memory: one pass over the lines, then one dictionary lookup per order.
        var totals = new Dictionary<int, (int Lines, long Cents)>(orders.Count);
        foreach (var line in lines)
        {
            ref var t = ref CollectionsMarshal.GetValueRefOrAddDefault(totals, line.OrderId, out _);
            t.Lines++;
            t.Cents += line.Quantity * line.UnitPriceCents;
        }

        var report = new List<OrderSummary>(orders.Count);
        foreach (var order in orders)
        {
            var customer = customers[order.CustomerId];
            var (count, cents) = totals.GetValueOrDefault(order.Id);
            report.Add(new OrderSummary(order.Id, customer.Name, customer.Country, count, cents));
        }

        return report;
    }
}
