public static class Solution
{
    public sealed record OrderLine(
        string Invoice, string CustomerCode, DateTime Date, string Sku, int Quantity, decimal UnitPrice);

    public static InvoiceReport BuildReport(InvoiceInput input)
    {
        var clock = Stopwatch.StartNew();

        // 1. Parse: CSV text -> order lines, with spans (level 2).
        List<OrderLine> orders = ParseOrders(input.OrderExport);
        double parseMs = clock.Elapsed.TotalMilliseconds;
        clock.Restart();

        // 2. Match: index the customers by code once, then every order line is one hash lookup
        // instead of a walk through the customer list.
        var customersByCode = new Dictionary<string, Customer>(input.Customers.Count);
        foreach (var customer in input.Customers)
            customersByCode[customer.Code] = customer;

        var matched = new List<(OrderLine Order, Customer Customer)>(orders.Count);
        int unmatched = 0;
        foreach (var order in orders)
        {
            if (!customersByCode.TryGetValue(order.CustomerCode, out Customer customer))
            {
                unmatched++; // a closed account: finance follows these up by hand
                continue;
            }
            matched.Add((order, customer));
        }
        double matchMs = clock.Elapsed.TotalMilliseconds;
        clock.Restart();

        // 3. Format: one fixed-width line per order, appended straight into one StringBuilder (level 2).
        var text = new StringBuilder();
        decimal grandTotal = 0;
        foreach (var (order, customer) in matched)
        {
            decimal net = Math.Round(order.Quantity * order.UnitPrice * (1 - customer.DiscountRate), 2);
            grandTotal += net;
            if (text.Length > 0)
                text.Append('\n');
            text.Append(CultureInfo.InvariantCulture,
                $"{order.Invoice,-18}{order.Date:yyyy-MM-dd}  {customer.Name,-30}{customer.Country,-4}{order.Sku,-11}{order.Quantity,5} x {order.UnitPrice,9:N2} -{customer.DiscountRate * 100,3:0}%{net,12:N2}");
        }
        double formatMs = clock.Elapsed.TotalMilliseconds;

        Console.WriteLine($"parse  {parseMs,8:F1} ms");
        Console.WriteLine($"match  {matchMs,8:F1} ms");
        Console.WriteLine($"format {formatMs,8:F1} ms");

        return new InvoiceReport(text.ToString(), matched.Count, unmatched, grandTotal);
    }

    // Walk the export once with spans: slice each row and field in place instead of splitting the
    // text into a string per row and another six strings per field. Only the three text fields the
    // report keeps become strings; the date and the numbers are parsed straight from the slices.
    static List<OrderLine> ParseOrders(string export)
    {
        var orders = new List<OrderLine>(export.Length / 56); // rows are about 57 characters
        ReadOnlySpan<char> rest = export;
        NextField(ref rest, '\n'); // skip the header

        while (!rest.IsEmpty)
        {
            ReadOnlySpan<char> row = NextField(ref rest, '\n');
            if (row.IsEmpty)
                continue;
            string invoice = NextField(ref row, ',').ToString();
            string customerCode = NextField(ref row, ',').ToString();
            DateTime date = ParseDate(NextField(ref row, ','));
            string sku = NextField(ref row, ',').ToString();
            int quantity = int.Parse(NextField(ref row, ','), CultureInfo.InvariantCulture);
            decimal unitPrice = decimal.Parse(row, NumberStyles.Number, CultureInfo.InvariantCulture);
            orders.Add(new OrderLine(invoice, customerCode, date, sku, quantity, unitPrice));
        }
        return orders;
    }

    // Returns the text up to the next separator and moves `rest` past it.
    static ReadOnlySpan<char> NextField(ref ReadOnlySpan<char> rest, char separator)
    {
        int end = rest.IndexOf(separator);
        if (end < 0)
        {
            var last = rest;
            rest = default;
            return last;
        }
        var field = rest[..end];
        rest = rest[(end + 1)..];
        return field;
    }

    // "2026-11-30". The format is fixed, so read the digits directly: ParseExact interprets the
    // format string and culture rules on every call.
    static DateTime ParseDate(ReadOnlySpan<char> s) =>
        new DateTime(Digits(s[..4]), Digits(s.Slice(5, 2)), Digits(s.Slice(8, 2)));

    static int Digits(ReadOnlySpan<char> s)
    {
        int value = 0;
        foreach (char c in s)
            value = value * 10 + (c - '0');
        return value;
    }
}
