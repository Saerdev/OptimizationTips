// The harness builds a small "database" and calls SalesReportService.Run. It's identical for every
// level, so the timings compare like with like. Setup is not timed; Execute (and every query the
// report sends to the database) is.

// ---------------------------------------------------------------- what the report returns

// One row of the quarterly report: revenue and units for one product category in one region.
public sealed record SalesReportRow(string Region, string Category, int Orders, long Units, decimal Revenue);

// Rows sorted by region, then category (ordinal). Orders = orders in that region with at least
// one line in that category.
public sealed record SalesReport(DateTime From, DateTime To, List<SalesReportRow> Rows);

public sealed record Input(Database Database, DateTime From, DateTime To);

// ---------------------------------------------------------------- the database

public enum Table { Regions, Customers, Products, Orders }

// A stand-in for a SQL database. The rows live "on the server" in arrays with the indexes a real
// schema would have (primary keys, orders by date, lines by order). Every public method is one
// query: it pays a fixed round-trip cost, then sends its rows back the way a database driver
// does, as arrays of boxed column values. The SQL in each comment is what it stands for.
public sealed class Database
{
    readonly (string Name, string Currency)[] _regions;
    readonly (string Name, string Email, string Phone, int RegionId, DateTime Since)[] _customers;
    readonly (string Sku, string Name, string Category, string Description, int PriceCents)[] _products;
    readonly (string Number, int CustomerId, DateTime PlacedAt, string Status, string ShipTo, string Notes)[] _orders; // sorted by PlacedAt
    readonly (int OrderId, int ProductId, int Quantity, int UnitPriceCents, int DiscountCents)[] _lines;        // sorted by OrderId
    readonly int[] _firstLine; // _firstLine[orderId - 1] .. _firstLine[orderId] are that order's lines

    public int Queries { get; private set; }
    public long RowsSent { get; private set; }

    internal Database(
        (string, string)[] regions,
        (string, string, string, int, DateTime)[] customers,
        (string, string, string, string, int)[] products,
        (string, int, DateTime, string, string, string)[] orders,
        (int, int, int, int, int)[] lines)
    {
        _regions = regions; _customers = customers; _products = products; _orders = orders; _lines = lines;
        _firstLine = new int[orders.Length + 1];
        int l = 0;
        for (int o = 0; o < orders.Length; o++)
        {
            _firstLine[o] = l;
            while (l < lines.Length && lines[l].Item1 == o + 1) l++;
        }
        _firstLine[orders.Length] = l;
    }

    // SELECT * FROM <table> WHERE Id = @id
    public object[] SelectById(Table table, int id)
    {
        RoundTrip("SELECT * FROM " + table + " WHERE Id = @id");
        return Row(table, id);
    }

    // SELECT * FROM <table> WHERE Id IN (@ids)
    public List<object[]> SelectByIds(Table table, IEnumerable<int> ids)
    {
        RoundTrip("SELECT * FROM " + table + " WHERE Id IN (@ids)");
        var rows = new List<object[]>();
        foreach (var id in ids) rows.Add(Row(table, id));
        return rows;
    }

    // SELECT * FROM Orders WHERE PlacedAt >= @from AND PlacedAt < @to
    public List<object[]> SelectOrdersPlacedBetween(DateTime from, DateTime to)
    {
        RoundTrip("SELECT * FROM Orders WHERE PlacedAt >= @from AND PlacedAt < @to");
        var rows = new List<object[]>();
        for (int i = FirstOrderAtOrAfter(from); i < _orders.Length && _orders[i].PlacedAt < to; i++)
            rows.Add(Row(Table.Orders, i + 1));
        return rows;
    }

    // SELECT * FROM OrderLines WHERE OrderId = @orderId
    public List<object[]> SelectLinesByOrderId(int orderId)
    {
        RoundTrip("SELECT * FROM OrderLines WHERE OrderId = @orderId");
        var rows = new List<object[]>();
        AddLines(rows, orderId);
        return rows;
    }

    // SELECT * FROM OrderLines WHERE OrderId IN (@orderIds)
    public List<object[]> SelectLinesByOrderIds(IEnumerable<int> orderIds)
    {
        RoundTrip("SELECT * FROM OrderLines WHERE OrderId IN (@orderIds)");
        var rows = new List<object[]>();
        foreach (var orderId in orderIds) AddLines(rows, orderId);
        return rows;
    }

    // A read query written for reports: only the columns the report needs, joined on the server.
    //
    //   SELECT o.Id, r.Name, p.Category, l.Quantity, l.UnitPriceCents, l.DiscountCents
    //   FROM OrderLines l
    //   JOIN Orders o    ON o.Id = l.OrderId
    //   JOIN Customers c ON c.Id = o.CustomerId
    //   JOIN Regions r   ON r.Id = c.RegionId
    //   JOIN Products p  ON p.Id = l.ProductId
    //   WHERE o.PlacedAt >= @from AND o.PlacedAt < @to
    //   ORDER BY o.Id
    public List<object[]> SelectSalesLines(DateTime from, DateTime to)
    {
        RoundTrip("SELECT o.Id, r.Name, p.Category, l.Quantity, l.UnitPriceCents, l.DiscountCents FROM OrderLines l JOIN ...");
        var rows = new List<object[]>();
        for (int o = FirstOrderAtOrAfter(from); o < _orders.Length && _orders[o].PlacedAt < to; o++)
        {
            var region = _regions[_customers[_orders[o].CustomerId - 1].RegionId - 1].Name;
            for (int l = _firstLine[o]; l < _firstLine[o + 1]; l++)
            {
                var line = _lines[l];
                rows.Add([o + 1, region, _products[line.ProductId - 1].Category, line.Quantity, line.UnitPriceCents, line.DiscountCents]);
            }
        }
        RowsSent += rows.Count;
        return rows;
    }

    object[] Row(Table table, int id)
    {
        RowsSent++;
        int i = id - 1;
        switch (table)
        {
            case Table.Regions:
                var r = _regions[i];
                return [id, r.Name, r.Currency];
            case Table.Customers:
                var c = _customers[i];
                return [id, c.Name, c.Email, c.Phone, c.RegionId, c.Since];
            case Table.Products:
                var p = _products[i];
                return [id, p.Sku, p.Name, p.Category, p.Description, p.PriceCents];
            default:
                var o = _orders[i];
                return [id, o.Number, o.CustomerId, o.PlacedAt, o.Status, o.ShipTo, o.Notes];
        }
    }

    void AddLines(List<object[]> rows, int orderId)
    {
        for (int l = _firstLine[orderId - 1]; l < _firstLine[orderId]; l++)
        {
            var line = _lines[l];
            rows.Add([l + 1, line.OrderId, line.ProductId, line.Quantity, line.UnitPriceCents, line.DiscountCents]);
            RowsSent++;
        }
    }

    int FirstOrderAtOrAfter(DateTime at)
    {
        int lo = 0, hi = _orders.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) >>> 1;
            if (_orders[mid].PlacedAt < at) lo = mid + 1; else hi = mid;
        }
        return lo;
    }

    // What every query costs before its first row arrives: sending the SQL, parsing and planning
    // it, and waiting for the answer. On a real network that's 0.1–1 ms; here it is about
    // 10 microseconds of CPU, so the lesson still runs in a browser tab.
    const int RoundTripWork = 13_000;
    static uint _sink;

    void RoundTrip(string sql)
    {
        Queries++;
        uint h = 2166136261;
        foreach (char ch in sql) h = (h ^ ch) * 16777619;
        for (int i = 0; i < RoundTripWork; i++) h = h * 1103515245 + 12345;
        _sink ^= h;
    }
}

public static class Harness
{
    static readonly string[] RegionNames =
        ["Benelux", "France", "Germany", "Iberia", "Italy", "Nordics", "Poland", "United Kingdom"];

    static readonly string[] Categories =
        ["Audio", "Cameras", "Cables", "Gaming", "Kitchen", "Laptops", "Lighting", "Networking", "Phones", "Storage", "Tools", "Wearables"];

    // size = orders placed in the report's quarter. The database holds a whole year (4x as many),
    // the customers who placed them, 600 products and 8 regions.
    public static Input Setup(int size)
    {
        var random = new Random(42);
        var year = new DateTime(2025, 1, 1);

        var regions = RegionNames.Select(n => (n, n == "United Kingdom" ? "GBP" : n == "Poland" ? "PLN" : "EUR")).ToArray();

        int customerCount = Math.Max(100, size / 3);
        var customers = new (string, string, string, int, DateTime)[customerCount];
        for (int i = 0; i < customerCount; i++)
            customers[i] = ($"Customer {i + 1}", $"customer{i + 1}@example.com", $"+31 6 {random.Next(10_000_000, 99_999_999)}",
                Math.Min(random.Next(8), random.Next(8)) + 1, year.AddDays(-random.Next(2000)));

        var products = new (string, string, string, string, int)[600];
        for (int i = 0; i < products.Length; i++)
            products[i] = ($"SKU-{i + 1:D5}", $"Product {i + 1}", Categories[random.Next(Categories.Length)],
                "A product description that the report never reads, but SELECT * sends anyway.", random.Next(199, 150_000));

        int orderCount = size * 4;
        var placed = new DateTime[orderCount];
        for (int i = 0; i < orderCount; i++) placed[i] = year.AddMinutes(random.Next(365 * 24 * 60));
        Array.Sort(placed);

        string[] statuses = ["Paid", "Shipped", "Shipped", "Shipped", "Delivered", "Refunded"];
        var orders = new (string, int, DateTime, string, string, string)[orderCount];
        var lines = new List<(int, int, int, int, int)>(orderCount * 4);
        for (int i = 0; i < orderCount; i++)
        {
            orders[i] = ($"ORD-{i + 1:D7}", random.Next(customerCount) + 1, placed[i], statuses[random.Next(statuses.Length)],
                $"{random.Next(1, 300)} Main Street", random.Next(10) == 0 ? "Leave at the door" : "");
            int lineCount = 1 + random.Next(4) + random.Next(3); // 1..7, about 3.5
            for (int l = 0; l < lineCount; l++)
            {
                int product = random.Next(products.Length);
                int price = products[product].Item5;
                int quantity = random.Next(5) == 0 ? random.Next(2, 6) : 1;
                int discount = random.Next(4) == 0 ? price * quantity / 10 : 0;
                lines.Add((i + 1, product + 1, quantity, price, discount));
            }
        }

        var db = new Database(regions, customers, products, orders, [.. lines]);
        return new Input(db, new DateTime(2025, 4, 1), new DateTime(2025, 7, 1)); // Q2: about a quarter of the year
    }

    public static SalesReport Execute(Input input)
    {
        int queries = input.Database.Queries;
        long rows = input.Database.RowsSent;
        var report = SalesReportService.Run(input.Database, input.From, input.To);
        Console.WriteLine($"{input.Database.Queries - queries:N0} queries, {input.Database.RowsSent - rows:N0} rows sent by the database");
        return report;
    }

    public static string Describe(SalesReport report)
    {
        decimal revenue = 0, checksum = 0;
        long units = 0;
        for (int i = 0; i < report.Rows.Count; i++)
        {
            var r = report.Rows[i];
            revenue += r.Revenue;
            units += r.Units;
            checksum += r.Revenue * (i % 7 + 1) + r.Orders * (i % 5 + 1) + r.Units;
        }
        var first = report.Rows[0];
        return $"{report.Rows.Count} rows, revenue {revenue:F2}, {units} units, " +
               $"{first.Region}/{first.Category} = {first.Revenue:F2} in {first.Orders} orders, checksum {checksum:F2}";
    }
}
