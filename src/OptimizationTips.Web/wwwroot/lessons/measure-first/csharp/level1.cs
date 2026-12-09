public static class Solution
{
    public sealed record OrderLine(
        string Invoice, string CustomerCode, DateTime Date, string Sku, int Quantity, decimal UnitPrice);

    public static InvoiceReport BuildReport(InvoiceInput input)
    {
        // Time each stage separately, so we know where the time goes.
        var clock = Stopwatch.StartNew();

        // 1. Parse: CSV text -> order lines.
        List<OrderLine> orders = ParseOrders(input.OrderExport);
        double parseMs = clock.Elapsed.TotalMilliseconds;
        clock.Restart();

        // 2. Match: find the customer for every order line.
        var matched = new List<(OrderLine Order, Customer Customer)>(orders.Count);
        int unmatched = 0;
        foreach (var order in orders)
        {
            Customer customer = input.Customers.Find(c => c.Code == order.CustomerCode);
            if (customer == null)
            {
                unmatched++; // a closed account: finance follows these up by hand
                continue;
            }
            matched.Add((order, customer));
        }
        double matchMs = clock.Elapsed.TotalMilliseconds;
        clock.Restart();

        // 3. Format: one fixed-width line per order, the way finance's spreadsheet import expects.
        var lines = new List<string>(matched.Count);
        decimal grandTotal = 0;
        foreach (var (order, customer) in matched)
        {
            decimal net = Math.Round(order.Quantity * order.UnitPrice * (1 - customer.DiscountRate), 2);
            grandTotal += net;
            lines.Add(string.Format(CultureInfo.InvariantCulture,
                "{0,-18}{1:yyyy-MM-dd}  {2,-30}{3,-4}{4,-11}{5,5} x {6,9:N2} -{7,3:0}%{8,12:N2}",
                order.Invoice, order.Date, customer.Name, customer.Country, order.Sku,
                order.Quantity, order.UnitPrice, customer.DiscountRate * 100, net));
        }
        string text = string.Join("\n", lines);
        double formatMs = clock.Elapsed.TotalMilliseconds;

        Console.WriteLine($"parse  {parseMs,8:F1} ms");
        Console.WriteLine($"match  {matchMs,8:F1} ms");
        Console.WriteLine($"format {formatMs,8:F1} ms");

        return new InvoiceReport(text, lines.Count, unmatched, grandTotal);
    }

    // One pattern describes a valid order line; anything else in the export is a bug upstream,
    // and we'd rather fail the job than send finance a report with lines missing.
    static readonly Regex OrderLinePattern = new(
        @"^(?<invoice>INV-\d{4}-\d{7}),(?<customer>CUST-\d+),(?<date>\d{4}-\d{2}-\d{2})," +
        @"(?<sku>SKU-\d{5}),(?<quantity>\d+),(?<price>\d+\.\d{2})$");

    static List<OrderLine> ParseOrders(string export)
    {
        var orders = new List<OrderLine>();
        string[] rows = export.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 1; i < rows.Length; i++) // row 0 is the header
        {
            Match match = OrderLinePattern.Match(rows[i]);
            if (!match.Success)
                throw new FormatException($"Order export row {i} is malformed: {rows[i]}");

            orders.Add(new OrderLine(
                Invoice: match.Groups["invoice"].Value,
                CustomerCode: match.Groups["customer"].Value,
                Date: DateTime.ParseExact(match.Groups["date"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Sku: match.Groups["sku"].Value,
                Quantity: int.Parse(match.Groups["quantity"].Value, CultureInfo.InvariantCulture),
                UnitPrice: decimal.Parse(match.Groups["price"].Value, CultureInfo.InvariantCulture)));
        }
        return orders;
    }
}
