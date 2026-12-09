// =====================================================================================
// The order service, reference solution. Same parts, same output; each part now does
// its expensive work once per day instead of once per order or per line.
// =====================================================================================

public static class OrderService
{
    public static DayResult ProcessDay(Database db, DateOnly day)
    {
        var repository = new OrderRepository(db);
        var pricing = new PricingEngine(db.Setting("pricing_rules"));   // rules parsed once
        var taxes = new TaxTable(db.Setting("tax_table"));               // table parsed once
        var discounts = new DiscountService(db.AllDiscountCodes(), day); // codes indexed once

        var bus = new EventBus();
        var loyalty = new LoyaltyHandler();
        var fraud = new DiscountAbuseMonitor();
        var ticker = new SalesTicker();
        bus.Subscribe<OrderCompleted>(loyalty);
        bus.Subscribe<DiscountRejected>(fraud);
        bus.Subscribe<LinePriced>(ticker);
        bus.Subscribe<OrderCompleted>(ticker);
        bus.Subscribe<ReceiptIssued>(new AuditTrail());

        var checkout = new Checkout(pricing, taxes, discounts, bus);
        var orders = repository.OrdersPlacedOn(day); // a handful of set-based queries, everything loaded
        var processed = new List<ProcessedOrder>(orders.Count);
        var receipts = new List<string>(orders.Count);
        var receipt = new StringBuilder(512);
        var digest = new StringBuilder(orders.Count * 28);
        long net = 0, discount = 0, tax = 0;

        foreach (var order in orders)
        {
            var result = checkout.Price(order);
            processed.Add(result);
            net += result.NetCents;
            discount += result.DiscountCents;
            tax += result.TaxCents;

            receipt.Clear();
            Receipts.Build(receipt, order, result);
            string text = receipt.ToString();
            receipts.Add(text);
            bus.Publish(new ReceiptIssued(order.Id, text.Length));

            digest.Append(order.Id).Append(';').Append(order.Customer.Id).Append(';');
            Money.Append(digest, result.NetCents + result.TaxCents).Append('\n');
        }

        return new DayResult(processed.Count, net, discount, tax, fraud.Rejections, loyalty.Points, bus.Deliveries,
            receipts, digest.ToString(), DailyReport.Build(processed));
    }
}

// ---------------------------------------------------------------- domain model

public sealed class Customer(int id, string name, string country, string tier)
{
    public int Id { get; } = id;
    public string Name { get; } = name;
    public string Country { get; } = country;
    public string Tier { get; } = tier;
}

public sealed class Product(int id, string name, string category, long priceCents)
{
    public int Id { get; } = id;
    public string Name { get; } = name;
    public string Category { get; } = category;
    public long PriceCents { get; } = priceCents;
}

// Plain data: the repository loads everything a use case needs before handing the orders out.
public sealed class Order(int id, int hour, string discountCode, Customer customer, List<OrderLine> lines)
{
    public int Id { get; } = id;
    public int Hour { get; } = hour;
    public string DiscountCode { get; } = discountCode;
    public Customer Customer { get; } = customer;
    public IReadOnlyList<OrderLine> Lines { get; } = lines;
}

public sealed class OrderLine(int id, int quantity, Product product)
{
    public int Id { get; } = id;
    public int Quantity { get; } = quantity;
    public Product Product { get; } = product;
}

public sealed class OrderRepository(Database db)
{
    const int BatchSize = 1_000; // ids per IN list, well under the database's parameter limit

    // The day's orders with their customers, lines and products: one query per table (plus batches).
    public List<Order> OrdersPlacedOn(DateOnly day)
    {
        var orderRows = db.OrdersPlacedOn(day);
        var lineRows = db.LinesForOrdersPlacedOn(day);

        var products = new Dictionary<int, Product>();
        foreach (var batch in lineRows.Select(l => l.ProductId).Distinct().Chunk(BatchSize))
            foreach (var row in db.ProductsByIds(batch))
                products[row.Id] = new Product(row.Id, row.Name, row.Category, row.PriceCents);

        var customers = new Dictionary<int, Customer>();
        foreach (var batch in orderRows.Select(o => o.CustomerId).Distinct().Chunk(BatchSize))
            foreach (var row in db.CustomersByIds(batch))
                customers[row.Id] = new Customer(row.Id, row.Name, row.Country, row.Tier);

        // Lines arrive sorted by id, so each order's list keeps the same order as before.
        var linesByOrder = new Dictionary<int, List<OrderLine>>(orderRows.Count);
        foreach (var row in lineRows)
        {
            if (!linesByOrder.TryGetValue(row.OrderId, out var list))
                linesByOrder.Add(row.OrderId, list = new List<OrderLine>(4));
            list.Add(new OrderLine(row.Id, row.Quantity, products[row.ProductId]));
        }

        var orders = new List<Order>(orderRows.Count);
        foreach (var row in orderRows)
            orders.Add(new Order(row.Id, row.Hour, row.DiscountCode, customers[row.CustomerId],
                linesByOrder.GetValueOrDefault(row.Id) ?? []));
        return orders;
    }
}

// ---------------------------------------------------------------- pricing

public sealed record PricedLine(string ProductName, string Category, int Quantity, long GrossCents, long DiscountCents, long NetCents, long TaxCents);

public sealed record ProcessedOrder(int OrderId, string Country, int Hour, List<PricedLine> Lines, long NetCents, long DiscountCents, long TaxCents);

public sealed class Checkout(PricingEngine pricing, TaxTable taxes, DiscountService discounts, EventBus bus)
{
    public ProcessedOrder Price(Order order)
    {
        var customer = order.Customer;
        var lines = new List<PricedLine>(order.Lines.Count);
        long net = 0, discount = 0, tax = 0;

        foreach (var line in order.Lines)
        {
            var product = line.Product;
            long gross = product.PriceCents * line.Quantity;

            int rulePercent = pricing.PercentFor(product.Category, line.Quantity, customer.Tier, customer.Country);
            long ruleDiscount = gross * rulePercent / 100;

            long codeDiscount = 0;
            if (order.DiscountCode != null)
            {
                var (codePercent, rejection) = discounts.Check(order.DiscountCode, product.Category);
                if (rejection == null) codeDiscount = (gross - ruleDiscount) * codePercent / 100;
                else bus.Publish(new DiscountRejected(order.Id, order.DiscountCode, rejection));
            }

            long lineNet = gross - ruleDiscount - codeDiscount;
            long lineTax = (lineNet * taxes.RatePercent(customer.Country, product.Category) + 50) / 100;
            lines.Add(new PricedLine(product.Name, product.Category, line.Quantity, gross, ruleDiscount + codeDiscount, lineNet, lineTax));
            net += lineNet;
            discount += ruleDiscount + codeDiscount;
            tax += lineTax;
            bus.Publish(new LinePriced(order.Id, product.Category, lineNet));
        }

        var result = new ProcessedOrder(order.Id, customer.Country, order.Hour, lines, net, discount, tax);
        bus.Publish(new OrderCompleted(order.Id, customer.Tier, net));
        return result;
    }
}

// The same rule text, parsed once into conditions that compare values directly.
public sealed class PricingEngine
{
    const int MaxPercent = 15;

    enum Field { Category, Tier, Country, Quantity }

    readonly record struct Condition(Field Field, bool AtLeast, string Text, int Number);

    readonly record struct Rule(Condition[] Conditions, int Percent);

    readonly Rule[] rules;

    public PricingEngine(string text)
    {
        rules = [.. text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(ParseRule)];
    }

    public int PercentFor(string category, int quantity, string tier, string country)
    {
        int percent = 0;
        foreach (var rule in rules)
        {
            bool matches = true;
            foreach (var c in rule.Conditions)
            {
                bool ok = c.Field switch
                {
                    Field.Quantity => c.AtLeast ? quantity >= c.Number : quantity == c.Number,
                    Field.Category => Compare(category, c),
                    Field.Tier => Compare(tier, c),
                    _ => Compare(country, c),
                };
                if (!ok) { matches = false; break; }
            }
            if (matches) percent += rule.Percent;
        }
        return Math.Min(percent, MaxPercent);
    }

    // Text fields only support "=", like the original; ">=" on text compares it as a number.
    static bool Compare(string actual, Condition c) =>
        c.AtLeast ? int.Parse(actual, CultureInfo.InvariantCulture) >= c.Number : actual == c.Text;

    static Rule ParseRule(string rule)
    {
        var parts = rule.Split(" then ");
        var conditions = parts[0].Substring("when ".Length).Split(" and ").Select(ParseCondition).ToArray();
        return new Rule(conditions, int.Parse(parts[1].Split(' ')[1], CultureInfo.InvariantCulture));
    }

    static Condition ParseCondition(string condition)
    {
        var tokens = condition.Split(' ');
        var field = tokens[0] switch
        {
            "category" => Field.Category,
            "tier" => Field.Tier,
            "country" => Field.Country,
            "quantity" => Field.Quantity,
            _ => throw new FormatException($"Unknown field in pricing rule: {condition}"),
        };
        bool atLeast = tokens[1] switch
        {
            "=" => false,
            ">=" => true,
            _ => throw new FormatException($"Unknown operator in pricing rule: {condition}"),
        };
        int number = 0;
        if (atLeast || field == Field.Quantity) number = int.Parse(tokens[2], CultureInfo.InvariantCulture);
        return new Condition(field, atLeast, tokens[2], number);
    }
}

// VAT rates parsed once into a dictionary.
public sealed class TaxTable
{
    readonly Dictionary<(string Country, string Category), int> rates = [];

    public TaxTable(string table)
    {
        foreach (var line in table.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = line.Split(' ');
            rates.TryAdd((fields[0], fields[1]), int.Parse(fields[2], CultureInfo.InvariantCulture)); // first line wins, as before
        }
    }

    public int RatePercent(string country, string category) =>
        rates.TryGetValue((country, category), out int rate) ? rate : throw new InvalidOperationException($"No tax rate for {category} in {country}");
}

// ---------------------------------------------------------------- discount codes

public sealed class DiscountService(List<DiscountCodeRow> codes, DateOnly day)
{
    static readonly Regex Format = new(@"^[A-Z]{4}\d{2}$");

    readonly Dictionary<string, DiscountCodeRow> byCode = codes.GroupBy(c => c.Code).ToDictionary(g => g.Key, g => g.First());

    // For one day the answer only depends on (code, category), and the same pairs repeat all day.
    readonly Dictionary<(string Code, string Category), (int Percent, string Rejection)> checks = [];

    // The code's percentage, or the reason it doesn't apply. A rejected code is an expected outcome,
    // not an exceptional one, so it's a return value.
    public (int Percent, string Rejection) Check(string code, string category)
    {
        if (!checks.TryGetValue((code, category), out var result))
            checks.Add((code, category), result = Evaluate(code, category));
        return result;
    }

    (int, string) Evaluate(string code, string category)
    {
        if (!Format.IsMatch(code) || !byCode.TryGetValue(code, out var found))
            return (0, $"'{code}' is not a valid discount code");
        if (day < found.ValidFrom || day > found.ValidTo)
            return (0, $"'{code}' has expired");
        if (found.Category != "*" && found.Category != category)
            return (0, $"'{code}' does not apply to {category}");
        return (found.Percent, null);
    }
}

// ---------------------------------------------------------------- receipts

public static class Money
{
    public static string Format(long cents) =>
        cents < 0 ? "-" + Format(-cents) : $"{cents / 100}.{cents % 100:D2}";

    public static StringBuilder Append(StringBuilder sb, long cents)
    {
        if (cents < 0) { sb.Append('-'); cents = -cents; }
        return sb.Append(cents / 100).Append('.').Append((char)('0' + cents % 100 / 10)).Append((char)('0' + cents % 10));
    }
}

public static class Receipts
{
    public static void Build(StringBuilder receipt, Order order, ProcessedOrder result)
    {
        receipt.Append($"Receipt #{order.Id} for {order.Customer.Name} ({order.Customer.Country})\n");
        foreach (var line in result.Lines)
            receipt.Append($"  {line.Quantity,2} x {line.ProductName,-28} {Money.Format(line.GrossCents),10} {Money.Format(-line.DiscountCents),9}\n");
        receipt.Append($"Net {Money.Format(result.NetCents)}  Tax {Money.Format(result.TaxCents)}  Total {Money.Format(result.NetCents + result.TaxCents)}\n");
    }
}

// ---------------------------------------------------------------- domain events

public sealed record LinePriced(int OrderId, string Category, long NetCents);
public sealed record OrderCompleted(int OrderId, string Tier, long NetCents);
public sealed record DiscountRejected(int OrderId, string Code, string Reason);
public sealed record ReceiptIssued(int OrderId, int Length);

public interface IHandle<in TEvent>
{
    void Handle(TEvent e);
}

// Handlers are registered per event type up front; Publish<T> calls them directly.
public sealed class EventBus
{
    readonly Dictionary<Type, object> handlers = [];

    public int Deliveries { get; private set; }

    public void Subscribe<TEvent>(IHandle<TEvent> handler)
    {
        if (!handlers.TryGetValue(typeof(TEvent), out var list))
            handlers.Add(typeof(TEvent), list = new List<IHandle<TEvent>>());
        ((List<IHandle<TEvent>>)list).Add(handler);
    }

    public void Publish<TEvent>(TEvent e)
    {
        if (!handlers.TryGetValue(typeof(TEvent), out var list)) return;
        foreach (var handler in (List<IHandle<TEvent>>)list)
        {
            handler.Handle(e);
            Deliveries++;
        }
    }
}

public sealed class LoyaltyHandler : IHandle<OrderCompleted>
{
    public long Points { get; private set; }
    public void Handle(OrderCompleted e) => Points += e.NetCents / 100 * (e.Tier == "gold" ? 2 : 1);
}

public sealed class DiscountAbuseMonitor : IHandle<DiscountRejected>
{
    readonly Dictionary<string, int> byCode = [];
    public int Rejections { get; private set; }
    public void Handle(DiscountRejected e)
    {
        Rejections++;
        byCode[e.Code] = byCode.GetValueOrDefault(e.Code) + 1;
    }
}

public sealed class SalesTicker : IHandle<LinePriced>, IHandle<OrderCompleted>
{
    readonly Dictionary<string, long> netByCategory = [];
    public int Orders { get; private set; }
    public void Handle(LinePriced e) => netByCategory[e.Category] = netByCategory.GetValueOrDefault(e.Category) + e.NetCents;
    public void Handle(OrderCompleted e) => Orders++;
}

public sealed class AuditTrail : IHandle<ReceiptIssued>
{
    public long ReceiptCharacters { get; private set; }
    public void Handle(ReceiptIssued e) => ReceiptCharacters += e.Length;
}

// ---------------------------------------------------------------- the daily report

public static class DailyReport
{
    // One pass over the lines collects every total the report prints.
    public static string Build(List<ProcessedOrder> orders)
    {
        var byCategory = new Dictionary<string, (long Net, long Tax)>();
        var byCountry = new Dictionary<string, (long Net, long Tax)>();
        var netByHour = new long[24];
        var linesByHour = new int[24];

        foreach (var order in orders)
        {
            ref var country = ref CollectionsMarshal.GetValueRefOrAddDefault(byCountry, order.Country, out _);
            foreach (var line in order.Lines)
            {
                ref var category = ref CollectionsMarshal.GetValueRefOrAddDefault(byCategory, line.Category, out _);
                category.Net += line.NetCents;
                category.Tax += line.TaxCents;
                country.Net += line.NetCents;
                country.Tax += line.TaxCents;
                netByHour[order.Hour] += line.NetCents;
                linesByHour[order.Hour]++;
            }
        }

        var report = new StringBuilder("By category\n");
        foreach (var (name, t) in byCategory.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            report.Append($"  {name,-10} net {Money.Format(t.Net),12}  tax {Money.Format(t.Tax),11}\n");
        report.Append("By country\n");
        foreach (var (name, t) in byCountry.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            report.Append($"  {name,-10} net {Money.Format(t.Net),12}  tax {Money.Format(t.Tax),11}\n");
        report.Append("By hour\n");
        for (int hour = 0; hour < 24; hour++)
            report.Append($"  {hour:D2}:00      net {Money.Format(netByHour[hour]),12}  lines {linesByHour[hour],6}\n");
        return report.ToString();
    }
}
