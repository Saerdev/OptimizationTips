// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// A customer account from the CRM export.
public sealed class Customer
{
    public string Code { get; init; } = "";        // "CUST-104233"
    public string Name { get; init; } = "";        // "Harbor Logistics Ltd"
    public string Country { get; init; } = "";     // "NL"
    public decimal DiscountRate { get; init; }     // 0.05 = 5% off every line
}

// What the nightly job gets: yesterday's order lines as CSV text from the shop, and the customer list.
public sealed record InvoiceInput(string OrderExport, List<Customer> Customers);

// The finished report: the text that gets mailed to finance, plus a few totals for the summary line.
public sealed record InvoiceReport(string Text, int Lines, int Unmatched, decimal GrandTotal);

public static class Harness
{
    static readonly string[] Companies =
        ["Harbor", "Northwind", "Bluebird", "Summit", "Riverside", "Copper", "Lakeside", "Granite",
         "Evergreen", "Silverline", "Oakridge", "Pioneer", "Redwood", "Westgate", "Brightway", "Ironbridge"];
    static readonly string[] Trades =
        ["Logistics", "Bakery", "Dental", "Hardware", "Studio", "Florists", "Electrics", "Pharmacy",
         "Garage", "Books", "Coffee", "Textiles"];
    static readonly string[] Suffixes = ["Ltd", "GmbH", "BV", "Inc", "& Sons", "SA", "AB", "Co"];
    static readonly string[] Countries = ["NL", "DE", "GB", "FR", "BE", "SE", "ES", "US", "PL", "IT"];
    static readonly decimal[] Discounts = [0m, 0m, 0m, 0.05m, 0.05m, 0.10m, 0.15m];

    // size = order lines in yesterday's export. There is one customer for every 8 lines, listed in
    // the order the CRM returns them (not sorted). About 1 line in 100 belongs to a closed account
    // that is no longer in the list; those are counted as unmatched and left out of the report.
    //
    //   invoice,customer,date,sku,quantity,unit_price
    //   INV-2026-0000001,CUST-104233,2026-11-30,SKU-40117,3,19.99
    public static InvoiceInput Setup(int size)
    {
        var random = new Random(42);

        int customerCount = Math.Max(50, size / 8);
        var codes = Enumerable.Range(100_000, customerCount).ToArray();
        random.Shuffle(codes);
        var customers = new List<Customer>(customerCount);
        foreach (int code in codes)
        {
            customers.Add(new Customer
            {
                Code = $"CUST-{code}",
                Name = $"{Companies[random.Next(Companies.Length)]} {Trades[random.Next(Trades.Length)]} {Suffixes[random.Next(Suffixes.Length)]}",
                Country = Countries[random.Next(Countries.Length)],
                DiscountRate = Discounts[random.Next(Discounts.Length)],
            });
        }

        var export = new StringBuilder(size * 60);
        export.Append("invoice,customer,date,sku,quantity,unit_price\n");
        var day = new DateTime(2026, 11, 1);
        for (int i = 0; i < size; i++)
        {
            int code = random.Next(100) == 0
                ? 900_000 + random.Next(1000)                     // a closed account
                : 100_000 + random.Next(customerCount);
            int quantity = random.Next(10) == 0 ? random.Next(10, 250) : random.Next(1, 10);
            int cents = random.Next(150, 25_000);
            export.Append("INV-2026-").Append((i + 1).ToString("D7", CultureInfo.InvariantCulture))
                  .Append(",CUST-").Append(code)
                  .Append(',').Append(day.AddDays(random.Next(30)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                  .Append(",SKU-").Append(random.Next(10_000, 99_999))
                  .Append(',').Append(quantity)
                  .Append(',').Append(cents / 100).Append('.').Append((cents % 100).ToString("D2", CultureInfo.InvariantCulture))
                  .Append('\n');
        }

        return new InvoiceInput(export.ToString(), customers);
    }

    public static InvoiceReport Execute(InvoiceInput input) => Solution.BuildReport(input);

    public static string Describe(InvoiceReport report)
    {
        ulong hash = 14695981039346656037;
        foreach (char c in report.Text)
            hash = (hash ^ c) * 1099511628211;
        int newline = report.Text.IndexOf('\n');
        return $"{report.Lines} lines, {report.Unmatched} unmatched, total {report.GrandTotal:F2}, " +
               $"{report.Text.Length} chars, first line \"{(newline < 0 ? report.Text : report.Text[..newline])}\", hash {hash:x16}";
    }
}
