public static class Solution
{
    // How many ids go into one IN (...) list. Well under the database's parameter limit.
    const int PageSize = 200;

    public static List<OrderSummary> DailySalesReport(Database db, DateOnly day)
    {
        var orders = db.OrdersPlacedOn(day);
        var report = new List<OrderSummary>(orders.Count);

        foreach (var page in orders.Chunk(PageSize))
        {
            // Two queries per page of orders, instead of two per order.
            var customerIds = page.Select(o => o.CustomerId).Distinct().ToList();
            var customers = db.CustomersByIds(customerIds).ToDictionary(c => c.Id);
            var linesByOrder = db.LinesByOrderIds(page.Select(o => o.Id).ToList()).ToLookup(l => l.OrderId);

            foreach (var order in page)
            {
                var customer = customers[order.CustomerId];
                var lines = linesByOrder[order.Id];
                report.Add(new OrderSummary(
                    order.Id,
                    customer.Name,
                    customer.Country,
                    lines.Count(),
                    lines.Sum(l => l.Quantity * l.UnitPriceCents)));
            }
        }

        return report;
    }
}
