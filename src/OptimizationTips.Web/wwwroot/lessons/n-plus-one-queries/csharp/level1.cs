public static class Solution
{
    // The daily sales report: every order placed on the day, with its customer and its total.
    public static List<OrderSummary> DailySalesReport(Database db, DateOnly day)
    {
        var report = new List<OrderSummary>();

        foreach (var order in db.OrdersPlacedOn(day))
        {
            var customer = db.CustomerById(order.CustomerId);
            var lines = db.LinesByOrderId(order.Id);

            report.Add(new OrderSummary(
                order.Id,
                customer.Name,
                customer.Country,
                lines.Count,
                lines.Sum(l => l.Quantity * l.UnitPriceCents)));
        }

        return report;
    }
}
