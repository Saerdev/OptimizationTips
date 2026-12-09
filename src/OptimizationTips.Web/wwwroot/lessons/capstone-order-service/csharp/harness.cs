// The harness builds the test data and calls your OrderService. It's identical for the starting
// code and the reference, so the timings compare like with like. Setup is not timed; Execute is.

// ---------------------------------------------------------------- rows, as the database stores them

public sealed class ProductRow
{
    public int Id { get; init; }
    public string Name { get; init; }
    public string Category { get; init; }
    public long PriceCents { get; init; }
}

public sealed class CustomerRow
{
    public int Id { get; init; }
    public string Name { get; init; }
    public string Country { get; init; }
    public string Tier { get; init; }          // "standard" or "gold"
}

public sealed class OrderRow
{
    public int Id { get; init; }
    public int CustomerId { get; init; }
    public DateOnly PlacedOn { get; init; }
    public int Hour { get; init; }             // 0-23, local time
    public string DiscountCode { get; init; }  // null when the customer didn't enter one
}

public sealed class OrderLineRow
{
    public int Id { get; init; }
    public int OrderId { get; init; }
    public int ProductId { get; init; }
    public int Quantity { get; init; }
}

public sealed class DiscountCodeRow
{
    public string Code { get; init; }
    public string Category { get; init; }      // "*" means every category
    public int Percent { get; init; }
    public DateOnly ValidFrom { get; init; }
    public DateOnly ValidTo { get; init; }
}

// ---------------------------------------------------------------- the database

// A stand-in for the real database and its driver. Every method call is one query: one round trip.
//
// What a query costs here, as CPU work (a real one also waits on the network, which this leaves out):
//   1. The SQL text is formatted by the client and tokenized and parsed by the server, IN lists included.
//   2. The server runs it. Primary keys and orders.placed_on are indexed. order_lines.order_id is NOT,
//      so finding the lines of one order scans the whole table.
//   3. Every row in the result is copied into a new object for the caller, like a driver materializing rows.
public sealed class Database
{
    public const int MaxParameters = 2100;

    readonly Dictionary<int, ProductRow> products;
    readonly Dictionary<int, CustomerRow> customers;
    readonly Dictionary<DateOnly, List<OrderRow>> ordersByDay;
    readonly OrderLineRow[] orderLines;
    readonly List<DiscountCodeRow> discountCodes;
    readonly Dictionary<string, string> settings;

    public int QueryCount { get; private set; }

    public Database(List<ProductRow> products, List<CustomerRow> customers, List<OrderRow> orders,
                    List<OrderLineRow> orderLines, List<DiscountCodeRow> discountCodes, Dictionary<string, string> settings)
    {
        this.products = products.ToDictionary(p => p.Id);
        this.customers = customers.ToDictionary(c => c.Id);
        ordersByDay = orders.GroupBy(o => o.PlacedOn).ToDictionary(g => g.Key, g => g.OrderBy(o => o.Id).ToList());
        this.orderLines = [.. orderLines];
        this.discountCodes = discountCodes;
        this.settings = settings;
    }

    // SELECT value FROM settings WHERE key = @key
    public string Setting(string key)
    {
        Run($"SELECT value FROM settings WHERE key = '{key}'");
        return settings[key];
    }

    // SELECT * FROM orders WHERE placed_on = @day ORDER BY id
    public List<OrderRow> OrdersPlacedOn(DateOnly day)
    {
        Run($"SELECT * FROM orders WHERE placed_on = '{day:yyyy-MM-dd}' ORDER BY id");
        return [.. ordersByDay.GetValueOrDefault(day, []).Select(Copy)];
    }

    // SELECT * FROM order_lines WHERE order_id = @orderId ORDER BY id   (no index: a full scan)
    public List<OrderLineRow> LinesByOrderId(int orderId)
    {
        Run($"SELECT * FROM order_lines WHERE order_id = {orderId} ORDER BY id");
        var rows = new List<OrderLineRow>();
        foreach (var line in orderLines)
            if (line.OrderId == orderId) rows.Add(Copy(line));
        rows.Sort((a, b) => a.Id.CompareTo(b.Id));
        return rows;
    }

    // SELECT l.* FROM order_lines l JOIN orders o ON o.id = l.order_id WHERE o.placed_on = @day ORDER BY l.id
    public List<OrderLineRow> LinesForOrdersPlacedOn(DateOnly day)
    {
        Run($"SELECT l.* FROM order_lines l JOIN orders o ON o.id = l.order_id WHERE o.placed_on = '{day:yyyy-MM-dd}' ORDER BY l.id");
        var wanted = ordersByDay.GetValueOrDefault(day, []).Select(o => o.Id).ToHashSet();
        var rows = new List<OrderLineRow>();
        foreach (var line in orderLines)
            if (wanted.Contains(line.OrderId)) rows.Add(Copy(line));
        rows.Sort((a, b) => a.Id.CompareTo(b.Id));
        return rows;
    }

    // SELECT * FROM products WHERE id = @id
    public ProductRow ProductById(int id)
    {
        Run($"SELECT * FROM products WHERE id = {id}");
        return products.TryGetValue(id, out var p) ? Copy(p) : null;
    }

    // SELECT * FROM products WHERE id IN (@id0, @id1, ...)
    public List<ProductRow> ProductsByIds(IReadOnlyCollection<int> ids)
    {
        var parsed = Run($"SELECT * FROM products WHERE id IN ({string.Join(", ", ids)})");
        var rows = new List<ProductRow>();
        foreach (int id in parsed)
            if (products.TryGetValue(id, out var p)) rows.Add(Copy(p));
        return rows;
    }

    // SELECT * FROM customers
    public List<CustomerRow> AllCustomers()
    {
        Run("SELECT * FROM customers ORDER BY id");
        return [.. customers.Values.OrderBy(c => c.Id).Select(Copy)];
    }

    // SELECT * FROM customers WHERE id IN (@id0, @id1, ...)
    public List<CustomerRow> CustomersByIds(IReadOnlyCollection<int> ids)
    {
        var parsed = Run($"SELECT * FROM customers WHERE id IN ({string.Join(", ", ids)})");
        var rows = new List<CustomerRow>();
        foreach (int id in parsed)
            if (customers.TryGetValue(id, out var c)) rows.Add(Copy(c));
        return rows;
    }

    // SELECT * FROM discount_codes
    public List<DiscountCodeRow> AllDiscountCodes()
    {
        Run("SELECT * FROM discount_codes");
        return [.. discountCodes.Select(Copy)];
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

    static ProductRow Copy(ProductRow p) => new() { Id = p.Id, Name = p.Name, Category = p.Category, PriceCents = p.PriceCents };
    static CustomerRow Copy(CustomerRow c) => new() { Id = c.Id, Name = c.Name, Country = c.Country, Tier = c.Tier };
    static OrderRow Copy(OrderRow o) => new() { Id = o.Id, CustomerId = o.CustomerId, PlacedOn = o.PlacedOn, Hour = o.Hour, DiscountCode = o.DiscountCode };
    static OrderLineRow Copy(OrderLineRow l) => new() { Id = l.Id, OrderId = l.OrderId, ProductId = l.ProductId, Quantity = l.Quantity };
    static DiscountCodeRow Copy(DiscountCodeRow d) => new() { Code = d.Code, Category = d.Category, Percent = d.Percent, ValidFrom = d.ValidFrom, ValidTo = d.ValidTo };
}

// ---------------------------------------------------------------- what the service produces

public sealed record DayResult(
    int Orders,
    long NetCents,             // after all discounts, before tax
    long DiscountCents,        // rule discounts + discount codes
    long TaxCents,
    int RejectedCodeLines,     // order lines where the order's discount code didn't apply
    long LoyaltyPoints,        // awarded by the loyalty handler
    int EventsHandled,         // every (event, handler) delivery
    List<string> Receipts,     // one per order, in order id order
    string Digest,             // the accounting digest: one line per order
    string Report);            // the daily sales report

public sealed record Input(Database Database, DateOnly Day);

public static class Harness
{
    public static readonly string[] Categories =
        ["audio", "books", "cameras", "computers", "garden", "grocery", "kitchen", "phones", "sports", "tools", "toys", "wearables"];
    public static readonly string[] Countries = ["DE", "FR", "NL", "SE", "PL", "ES", "IT", "AT"];
    static readonly string[] FirstNames = ["Ada", "Grace", "Linus", "Margaret", "Ken", "Barbara", "Dennis", "Frances", "Alan", "Radia"];
    static readonly string[] LastNames = ["Lovelace", "Hopper", "Torvalds", "Hamilton", "Thompson", "Liskov", "Ritchie", "Allen", "Turing", "Perlman"];
    static readonly string[] Adjectives = ["Compact", "Classic", "Smart", "Pro", "Eco", "Mini", "Ultra", "Basic"];

    // The pricing team's rules. Every matching rule applies; the percentages add up, capped at 15.
    const string PricingRules = """
        when category = books then percent 2
        when category = grocery and quantity >= 6 then percent 5
        when category = computers and quantity >= 2 then percent 4
        when category = phones and tier = gold then percent 3
        when category = audio and quantity >= 3 then percent 6
        when category = toys and country = DE then percent 2
        when category = toys and quantity >= 4 then percent 5
        when category = garden and country = SE then percent 4
        when category = garden and quantity >= 5 then percent 3
        when category = kitchen and tier = gold then percent 2
        when category = sports and country = NL then percent 3
        when category = wearables and quantity >= 2 then percent 5
        when category = cameras and tier = gold then percent 4
        when category = tools and quantity >= 3 then percent 4
        when tier = gold then percent 2
        when tier = gold and quantity >= 5 then percent 3
        when quantity >= 8 then percent 4
        when country = PL and quantity >= 4 then percent 2
        when country = IT and category = kitchen then percent 3
        when country = FR and category = books then percent 1
        when country = ES and category = sports then percent 2
        when country = AT and category = garden then percent 2
        """;

    // size = orders placed on the report day. The database also holds 14 earlier days of about
    // 1,500 orders each, 20,000 customers, 2,000 products and about 3 lines per order.
    public static Input Setup(int size)
    {
        var random = new Random(42);
        var day = new DateOnly(2024, 11, 29);

        var products = new List<ProductRow>();
        for (int i = 1; i <= 2_000; i++)
        {
            string category = Categories[random.Next(Categories.Length)];
            products.Add(new ProductRow
            {
                Id = i,
                Name = $"{Adjectives[random.Next(Adjectives.Length)]} {category} item {i}",
                Category = category,
                PriceCents = random.Next(199, 60_000),
            });
        }

        var customers = new List<CustomerRow>();
        for (int i = 1; i <= 20_000; i++)
            customers.Add(new CustomerRow
            {
                Id = i,
                Name = $"{FirstNames[random.Next(FirstNames.Length)]} {LastNames[random.Next(LastNames.Length)]}",
                Country = Countries[random.Next(Countries.Length)],
                Tier = random.Next(5) == 0 ? "gold" : "standard",
            });

        // Discount codes: some valid today, some expired, some for one category only.
        var codes = new List<DiscountCodeRow>();
        for (int i = 0; i < 40; i++)
        {
            int startOffset = random.Next(-60, 5);
            codes.Add(new DiscountCodeRow
            {
                Code = $"{(char)('A' + i % 26)}{(char)('A' + i * 7 % 26)}{(char)('A' + i * 11 % 26)}{(char)('A' + i * 3 % 26)}{10 + i}",
                Category = random.Next(3) == 0 ? "*" : Categories[random.Next(Categories.Length)],
                Percent = random.Next(5, 26),
                ValidFrom = day.AddDays(startOffset),
                ValidTo = day.AddDays(startOffset + random.Next(5, 60)),
            });
        }

        var orders = new List<OrderRow>();
        var lines = new List<OrderLineRow>();
        int orderId = 800_001, lineId = 5_000_001;
        for (int d = 14; d >= 0; d--)
        {
            int count = d == 0 ? size : 1_500;
            for (int i = 0; i < count; i++)
            {
                // A third of the orders carry a code; a few of those are typos.
                string code = null;
                if (random.Next(3) == 0)
                    code = random.Next(8) == 0 ? $"SAVE{random.Next(10, 99)}" : codes[random.Next(codes.Count)].Code;

                var order = new OrderRow
                {
                    Id = orderId++,
                    CustomerId = random.Next(1, 20_001),
                    PlacedOn = day.AddDays(-d),
                    Hour = Math.Min(23, (int)Math.Abs(random.NextDouble() * 8 + random.NextDouble() * 8 + 6)),
                    DiscountCode = code,
                };
                orders.Add(order);

                int lineCount = random.Next(1, 6);
                for (int l = 0; l < lineCount; l++)
                    lines.Add(new OrderLineRow
                    {
                        Id = lineId++,
                        OrderId = order.Id,
                        ProductId = random.Next(1, 2_001),
                        Quantity = random.Next(10) < 7 ? random.Next(1, 3) : random.Next(3, 12),
                    });
            }
        }

        // Rows aren't stored in id order on disk.
        for (int i = lines.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (lines[i], lines[j]) = (lines[j], lines[i]);
        }

        // VAT per country and category, as the finance team maintains it: "<country> <category> <percent>".
        var tax = new StringBuilder();
        int[] standardRates = [19, 20, 21, 25, 23, 21, 22, 20];
        for (int c = 0; c < Countries.Length; c++)
            foreach (var category in Categories)
            {
                int rate = category is "books" or "grocery" ? standardRates[c] / 3 : standardRates[c];
                tax.Append($"{Countries[c]} {category} {rate}\n");
            }

        var settings = new Dictionary<string, string>
        {
            ["pricing_rules"] = PricingRules,
            ["tax_table"] = tax.ToString(),
        };

        return new Input(new Database(products, customers, orders, lines, codes, settings), day);
    }

    public static DayResult Execute(Input input)
    {
        int before = input.Database.QueryCount;
        var result = OrderService.ProcessDay(input.Database, input.Day);
        Console.WriteLine($"Queries: {input.Database.QueryCount - before}");
        return result;
    }

    public static string Describe(DayResult r)
    {
        ulong receipts = 14695981039346656037;
        foreach (var receipt in r.Receipts) receipts = Hash(receipts, receipt);
        return $"{r.Orders} orders, net {Money(r.NetCents)}, discounts {Money(r.DiscountCents)}, tax {Money(r.TaxCents)}, " +
               $"{r.RejectedCodeLines} rejected code lines, {r.LoyaltyPoints} points, {r.EventsHandled} deliveries, " +
               $"receipts {receipts:x16}, digest {Hash(14695981039346656037, r.Digest):x16}, report {Hash(14695981039346656037, r.Report):x16}";
    }

    static ulong Hash(ulong h, string text)
    {
        foreach (char c in text) h = (h ^ c) * 1099511628211;
        return h;
    }

    static string Money(long cents) => $"{cents / 100}.{cents % 100:D2}";
}
