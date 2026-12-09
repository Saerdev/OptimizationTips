// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public sealed class Customer
{
    public int Id { get; init; }
    public string Name { get; init; }
    public string Country { get; init; }
}

public sealed class Order
{
    public int Id { get; init; }
    public int CustomerId { get; init; }
    public DateOnly PlacedOn { get; init; }
}

public sealed class OrderLine
{
    public int Id { get; init; }
    public int OrderId { get; init; }
    public string Sku { get; init; }
    public int Quantity { get; init; }
    public long UnitPriceCents { get; init; }
}

// One row of the daily sales report.
public sealed record OrderSummary(int OrderId, string CustomerName, string Country, int Lines, long TotalCents);

// A stand-in for the real database and its driver. Every method call is one query: one round trip.
//
// What a query costs here, as CPU work (a real one also waits on the network, which this leaves out):
//   1. The SQL text is formatted by the client and tokenized and parsed by the server, IN lists included.
//   2. The server runs it. customers.id and orders.placed_on are indexed. order_lines.order_id
//      is NOT (nobody added the index), so finding the lines of an order scans the whole table.
//   3. Every row in the result is copied into a new object for the caller, like a driver materializing rows.
public sealed class Database
{
    public const int MaxParameters = 2100; // like SQL Server: an IN list can't be longer than this

    readonly Dictionary<int, Customer> customers;
    readonly Dictionary<DateOnly, List<Order>> ordersByDay;
    readonly OrderLine[] orderLines;

    public int QueryCount { get; private set; }

    public Database(List<Customer> customers, List<Order> orders, List<OrderLine> orderLines)
    {
        this.customers = customers.ToDictionary(c => c.Id);
        ordersByDay = orders.GroupBy(o => o.PlacedOn).ToDictionary(g => g.Key, g => g.ToList());
        this.orderLines = [.. orderLines];
    }

    // SELECT * FROM orders WHERE placed_on = @day ORDER BY id
    public List<Order> OrdersPlacedOn(DateOnly day)
    {
        Run($"SELECT * FROM orders WHERE placed_on = '{day:yyyy-MM-dd}'");
        return [.. ordersByDay.GetValueOrDefault(day, []).Select(Copy)];
    }

    // SELECT * FROM customers WHERE id = @id
    public Customer CustomerById(int id)
    {
        Run($"SELECT * FROM customers WHERE id = {id}");
        return customers.TryGetValue(id, out var c) ? Copy(c) : null;
    }

    // SELECT * FROM customers WHERE id IN (@id0, @id1, ...)
    public List<Customer> CustomersByIds(IReadOnlyCollection<int> ids)
    {
        var parsed = Run($"SELECT * FROM customers WHERE id IN ({string.Join(", ", ids)})");
        var rows = new List<Customer>();
        foreach (int id in parsed)
            if (customers.TryGetValue(id, out var c)) rows.Add(Copy(c));
        return rows;
    }

    // SELECT * FROM order_lines WHERE order_id = @orderId   (no index: a full scan)
    public List<OrderLine> LinesByOrderId(int orderId)
    {
        Run($"SELECT * FROM order_lines WHERE order_id = {orderId}");
        var rows = new List<OrderLine>();
        foreach (var line in orderLines)
            if (line.OrderId == orderId) rows.Add(Copy(line));
        return rows;
    }

    // SELECT * FROM order_lines WHERE order_id IN (@id0, @id1, ...)   (one full scan)
    public List<OrderLine> LinesByOrderIds(IReadOnlyCollection<int> orderIds)
    {
        var wanted = Run($"SELECT * FROM order_lines WHERE order_id IN ({string.Join(", ", orderIds)}) ORDER BY id").ToHashSet();
        var rows = new List<OrderLine>();
        foreach (var line in orderLines)
            if (wanted.Contains(line.OrderId)) rows.Add(Copy(line));
        return rows;
    }

    // SELECT l.* FROM order_lines l JOIN orders o ON o.id = l.order_id WHERE o.placed_on = @day
    // The server hashes the day's order ids once, then makes one pass over order_lines.
    public List<OrderLine> LinesForOrdersPlacedOn(DateOnly day)
    {
        Run($"SELECT l.* FROM order_lines l JOIN orders o ON o.id = l.order_id WHERE o.placed_on = '{day:yyyy-MM-dd}'");
        var wanted = ordersByDay.GetValueOrDefault(day, []).Select(o => o.Id).ToHashSet();
        var rows = new List<OrderLine>();
        foreach (var line in orderLines)
            if (wanted.Contains(line.OrderId)) rows.Add(Copy(line));
        return rows;
    }

    // SELECT DISTINCT c.* FROM customers c JOIN orders o ON o.customer_id = c.id WHERE o.placed_on = @day
    public List<Customer> CustomersWithOrdersPlacedOn(DateOnly day)
    {
        Run($"SELECT DISTINCT c.* FROM customers c JOIN orders o ON o.customer_id = c.id WHERE o.placed_on = '{day:yyyy-MM-dd}'");
        var seen = new HashSet<int>();
        var rows = new List<Customer>();
        foreach (var order in ordersByDay.GetValueOrDefault(day, []))
            if (seen.Add(order.CustomerId) && customers.TryGetValue(order.CustomerId, out var c)) rows.Add(Copy(c));
        return rows;
    }

    // The server side of a round trip: tokenize the statement, check it, and read back its numbers.
    List<int> Run(string sql)
    {
        QueryCount++;
        var numbers = new List<int>();
        int tokens = 0;
        for (int i = 0; i < sql.Length;)
        {
            char ch = sql[i];
            if (char.IsWhiteSpace(ch)) { i++; continue; }
            int start = i;
            if (char.IsDigit(ch))
            {
                while (i < sql.Length && char.IsDigit(sql[i])) i++;
                numbers.Add(int.Parse(sql.AsSpan(start, i - start), CultureInfo.InvariantCulture));
            }
            else if (char.IsLetter(ch) || ch == '_')
            {
                while (i < sql.Length && (char.IsLetterOrDigit(sql[i]) || sql[i] == '_' || sql[i] == '.')) i++;
                string word = sql.Substring(start, i - start).ToUpperInvariant();
                if (word.Length == 0) throw new InvalidOperationException("bad token");
            }
            else if (ch == '\'')
            {
                i = sql.IndexOf('\'', i + 1) + 1;
                if (i == 0) throw new InvalidOperationException("unterminated string in " + sql);
            }
            else i++;
            tokens++;
        }
        if (tokens == 0 || numbers.Count > MaxParameters)
            throw new InvalidOperationException($"The query has {numbers.Count} parameters; the limit is {MaxParameters}.");
        return numbers;
    }

    static Customer Copy(Customer c) => new() { Id = c.Id, Name = c.Name, Country = c.Country };
    static Order Copy(Order o) => new() { Id = o.Id, CustomerId = o.CustomerId, PlacedOn = o.PlacedOn };
    static OrderLine Copy(OrderLine l) => new() { Id = l.Id, OrderId = l.OrderId, Sku = l.Sku, Quantity = l.Quantity, UnitPriceCents = l.UnitPriceCents };
}

public sealed record Input(Database Database, DateOnly Day);

public static class Harness
{
    static readonly string[] Countries = ["DE", "FR", "NL", "SE", "PL", "ES", "IT", "GB"];
    static readonly string[] FirstNames = ["Ada", "Grace", "Linus", "Margaret", "Ken", "Barbara", "Dennis", "Frances", "Alan", "Radia"];
    static readonly string[] LastNames = ["Lovelace", "Hopper", "Torvalds", "Hamilton", "Thompson", "Liskov", "Ritchie", "Allen", "Turing", "Perlman"];

    // size = orders placed on the report day. The database also holds 30 days of earlier orders
    // (about 1,000 a day), 20,000 customers, and about 3 lines per order.
    public static Input Setup(int size)
    {
        var random = new Random(42);
        var customers = new List<Customer>();
        for (int i = 1; i <= 20_000; i++)
            customers.Add(new Customer
            {
                Id = i,
                Name = $"{FirstNames[random.Next(FirstNames.Length)]} {LastNames[random.Next(LastNames.Length)]}",
                Country = Countries[random.Next(Countries.Length)],
            });

        var day = new DateOnly(2024, 3, 31);
        var orders = new List<Order>();
        var lines = new List<OrderLine>();
        int orderId = 500_001, lineId = 9_000_001;

        // Earlier days first, then the report day: ids grow with time, as they would.
        for (int d = 30; d >= 0; d--)
        {
            int count = d == 0 ? size : 1_000;
            for (int i = 0; i < count; i++)
            {
                var order = new Order { Id = orderId++, CustomerId = random.Next(1, 20_001), PlacedOn = day.AddDays(-d) };
                orders.Add(order);
                int lineCount = random.Next(1, 6);
                for (int l = 0; l < lineCount; l++)
                    lines.Add(new OrderLine
                    {
                        Id = lineId++,
                        OrderId = order.Id,
                        Sku = $"SKU-{random.Next(1, 800):D4}",
                        Quantity = random.Next(1, 4),
                        UnitPriceCents = random.Next(199, 25_000),
                    });
            }
        }

        // Rows aren't stored in id order on disk.
        for (int i = lines.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (lines[i], lines[j]) = (lines[j], lines[i]);
        }

        return new Input(new Database(customers, orders, lines), day);
    }

    public static List<OrderSummary> Execute(Input input)
    {
        int before = input.Database.QueryCount;
        var report = Solution.DailySalesReport(input.Database, input.Day);
        Console.WriteLine($"Queries: {input.Database.QueryCount - before}");
        return report;
    }

    public static string Describe(List<OrderSummary> report)
    {
        long total = 0, lines = 0, checksum = 0;
        for (int i = 0; i < report.Count; i++)
        {
            var r = report[i];
            total += r.TotalCents;
            lines += r.Lines;
            checksum = checksum * 31 + r.OrderId * 7 + r.TotalCents + r.CustomerName.Length * 3 + r.Country[0];
        }
        return $"{report.Count} orders, {lines} lines, total {total / 100}.{total % 100:D2}, " +
               $"first {report[0].OrderId} {report[0].CustomerName}, checksum {checksum}";
    }
}
