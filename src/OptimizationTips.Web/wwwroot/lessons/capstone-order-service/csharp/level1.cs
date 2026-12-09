using System.Reflection;

// =====================================================================================
// The order service: prices the day's orders, issues receipts, publishes domain events,
// and builds the accounting digest and the daily sales report.
// =====================================================================================

public static class OrderService
{
    public static DayResult ProcessDay(Database db, DateOnly day)
    {
        // Composition root: wire up the service's parts.
        var repository = new OrderRepository(db);
        var pricing = new PricingEngine(db.Setting("pricing_rules"));
        var taxes = new TaxTable(db.Setting("tax_table"));
        var discounts = new DiscountService(db);

        var bus = new EventBus();
        var loyalty = new LoyaltyHandler();
        var fraud = new DiscountAbuseMonitor();
        bus.Subscribe(loyalty);
        bus.Subscribe(fraud);
        bus.Subscribe(new SalesTicker());
        bus.Subscribe(new AuditTrail());

        var checkout = new Checkout(pricing, taxes, discounts, bus);
        var processed = new List<ProcessedOrder>();
        var receipts = new List<string>();
        string digest = "";

        foreach (var order in repository.OrdersPlacedOn(day))
        {
            var result = checkout.Price(order, day);
            processed.Add(result);

            string receipt = Receipts.Build(order, result);
            receipts.Add(receipt);
            bus.Publish(new ReceiptIssued(order.Id, receipt.Length));

            digest += $"{order.Id};{order.Customer.Id};{Money.Format(result.NetCents + result.TaxCents)}\n";
        }

        return new DayResult(
            processed.Count,
            processed.Sum(o => o.NetCents),
            processed.Sum(o => o.DiscountCents),
            processed.Sum(o => o.TaxCents),
            fraud.Rejections,
            loyalty.Points,
            bus.Deliveries,
            receipts,
            digest,
            DailyReport.Build(processed));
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

// Entities load their related data on first access, so callers never have to think about it.
public sealed class Order(OrderRepository repository, OrderRow row)
{
    Customer customer;
    List<OrderLine> lines;

    public int Id { get; } = row.Id;
    public int Hour { get; } = row.Hour;
    public string DiscountCode { get; } = row.DiscountCode;
    public Customer Customer => customer ??= repository.LoadCustomer(row.CustomerId);
    public IReadOnlyList<OrderLine> Lines => lines ??= repository.LoadLines(Id);
}

public sealed class OrderLine(OrderRepository repository, OrderLineRow row)
{
    Product product;

    public int Id { get; } = row.Id;
    public int Quantity { get; } = row.Quantity;
    public Product Product => product ??= repository.LoadProduct(row.ProductId);
}

public sealed class OrderRepository(Database db)
{
    List<CustomerRow> customers;

    public List<Order> OrdersPlacedOn(DateOnly day) =>
        db.OrdersPlacedOn(day).Select(row => new Order(this, row)).ToList();

    public List<OrderLine> LoadLines(int orderId) =>
        db.LinesByOrderId(orderId).Select(row => new OrderLine(this, row)).ToList();

    public Product LoadProduct(int productId)
    {
        var row = db.ProductById(productId) ?? throw new InvalidOperationException($"Unknown product {productId}");
        return new Product(row.Id, row.Name, row.Category, row.PriceCents);
    }

    public Customer LoadCustomer(int customerId)
    {
        customers ??= db.AllCustomers(); // the customer list is small enough to keep in memory
        var row = customers.FirstOrDefault(c => c.Id == customerId) ?? throw new InvalidOperationException($"Unknown customer {customerId}");
        return new Customer(row.Id, row.Name, row.Country, row.Tier);
    }
}

// ---------------------------------------------------------------- pricing

public sealed record PricedLine(string ProductName, string Category, int Quantity, long GrossCents, long DiscountCents, long NetCents, long TaxCents);

public sealed record ProcessedOrder(int OrderId, string Country, int Hour, List<PricedLine> Lines, long NetCents, long DiscountCents, long TaxCents);

public sealed class Checkout(PricingEngine pricing, TaxTable taxes, DiscountService discounts, EventBus bus)
{
    public ProcessedOrder Price(Order order, DateOnly day)
    {
        var customer = order.Customer;
        var lines = new List<PricedLine>();

        foreach (var line in order.Lines)
        {
            var product = line.Product;
            long gross = product.PriceCents * line.Quantity;

            int rulePercent = pricing.PercentFor(new PricingContext(product.Category, line.Quantity, customer.Tier, customer.Country));
            long ruleDiscount = gross * rulePercent / 100;

            long codeDiscount = 0;
            if (order.DiscountCode != null)
            {
                try
                {
                    int codePercent = discounts.Validate(order.DiscountCode, product.Category, day);
                    codeDiscount = (gross - ruleDiscount) * codePercent / 100;
                }
                catch (DiscountException e)
                {
                    bus.Publish(new DiscountRejected(order.Id, order.DiscountCode, e.Message));
                }
            }

            long net = gross - ruleDiscount - codeDiscount;
            long tax = (net * taxes.RatePercent(customer.Country, product.Category) + 50) / 100;
            lines.Add(new PricedLine(product.Name, product.Category, line.Quantity, gross, ruleDiscount + codeDiscount, net, tax));
            bus.Publish(new LinePriced(order.Id, product.Category, net));
        }

        var result = new ProcessedOrder(order.Id, customer.Country, order.Hour, lines,
            lines.Sum(l => l.NetCents), lines.Sum(l => l.DiscountCents), lines.Sum(l => l.TaxCents));
        bus.Publish(new OrderCompleted(order.Id, customer.Tier, result.NetCents));
        return result;
    }
}

public sealed record PricingContext(string Category, int Quantity, string Tier, string Country);

// The pricing team edits the rules as text, so the engine reads them as text:
//   when <field> <op> <value> [and <field> <op> <value>]... then percent <n>
// Every matching rule applies; the percentages add up, capped at 15.
public sealed class PricingEngine(string rules)
{
    const int MaxPercent = 15;

    public int PercentFor(PricingContext context)
    {
        int percent = 0;
        foreach (var rule in rules.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = rule.Split(" then ");
            var conditions = parts[0].Substring("when ".Length).Split(" and ");
            if (conditions.All(condition => Matches(condition, context)))
                percent += int.Parse(parts[1].Split(' ')[1], CultureInfo.InvariantCulture);
        }
        return Math.Min(percent, MaxPercent);
    }

    static bool Matches(string condition, PricingContext context)
    {
        var tokens = condition.Split(' ');
        string actual = tokens[0] switch
        {
            "category" => context.Category,
            "tier" => context.Tier,
            "country" => context.Country,
            "quantity" => context.Quantity.ToString(CultureInfo.InvariantCulture),
            _ => throw new FormatException($"Unknown field in pricing rule: {condition}"),
        };
        return tokens[1] switch
        {
            "=" => actual == tokens[2],
            ">=" => int.Parse(actual, CultureInfo.InvariantCulture) >= int.Parse(tokens[2], CultureInfo.InvariantCulture),
            _ => throw new FormatException($"Unknown operator in pricing rule: {condition}"),
        };
    }
}

// VAT rates as finance maintains them: one "<country> <category> <percent>" per line.
public sealed class TaxTable(string table)
{
    public int RatePercent(string country, string category)
    {
        foreach (var line in table.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = line.Split(' ');
            if (fields[0] == country && fields[1] == category)
                return int.Parse(fields[2], CultureInfo.InvariantCulture);
        }
        throw new InvalidOperationException($"No tax rate for {category} in {country}");
    }
}

// ---------------------------------------------------------------- discount codes

public class DiscountException(string message) : Exception(message);
public sealed class InvalidDiscountCodeException(string code) : DiscountException($"'{code}' is not a valid discount code");
public sealed class DiscountCodeExpiredException(string code) : DiscountException($"'{code}' has expired");
public sealed class DiscountNotApplicableException(string code, string category) : DiscountException($"'{code}' does not apply to {category}");

public sealed class DiscountService(Database db)
{
    List<DiscountCodeRow> codes;

    // Returns the code's percentage for this category, or throws a DiscountException saying why not.
    public int Validate(string code, string category, DateOnly day)
    {
        if (!new Regex(@"^[A-Z]{4}\d{2}$").IsMatch(code))
            throw new InvalidDiscountCodeException(code);

        codes ??= db.AllDiscountCodes();
        var found = codes.FirstOrDefault(c => c.Code == code) ?? throw new InvalidDiscountCodeException(code);
        if (day < found.ValidFrom || day > found.ValidTo)
            throw new DiscountCodeExpiredException(code);
        if (found.Category != "*" && found.Category != category)
            throw new DiscountNotApplicableException(code, category);
        return found.Percent;
    }
}

// ---------------------------------------------------------------- receipts

public static class Money
{
    public static string Format(long cents) =>
        cents < 0 ? "-" + Format(-cents) : $"{cents / 100}.{cents % 100:D2}";
}

public static class Receipts
{
    public static string Build(Order order, ProcessedOrder result)
    {
        string receipt = $"Receipt #{order.Id} for {order.Customer.Name} ({order.Customer.Country})\n";
        foreach (var line in result.Lines)
            receipt += $"  {line.Quantity,2} x {line.ProductName,-28} {Money.Format(line.GrossCents),10} {Money.Format(-line.DiscountCents),9}\n";
        receipt += $"Net {Money.Format(result.NetCents)}  Tax {Money.Format(result.TaxCents)}  Total {Money.Format(result.NetCents + result.TaxCents)}\n";
        return receipt;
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

// Handlers subscribe once; Publish finds every handler for the event's type.
public sealed class EventBus
{
    readonly List<object> handlers = [];

    public int Deliveries { get; private set; }

    public void Subscribe(object handler) => handlers.Add(handler);

    public void Publish(object e)
    {
        var handlerType = typeof(IHandle<>).MakeGenericType(e.GetType());
        MethodInfo handle = handlerType.GetMethod(nameof(IHandle<object>.Handle));
        foreach (var handler in handlers)
        {
            if (!handlerType.IsInstanceOfType(handler)) continue;
            handle.Invoke(handler, [e]);
            Deliveries++;
        }
    }
}

// Loyalty: 1 point per whole euro spent (net), 2 for gold customers.
public sealed class LoyaltyHandler : IHandle<OrderCompleted>
{
    public long Points { get; private set; }
    public void Handle(OrderCompleted e) => Points += e.NetCents / 100 * (e.Tier == "gold" ? 2 : 1);
}

// Watches for people trying codes that don't work.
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

// Feeds the live sales dashboard.
public sealed class SalesTicker : IHandle<LinePriced>, IHandle<OrderCompleted>
{
    readonly Dictionary<string, long> netByCategory = [];
    public int Orders { get; private set; }
    public void Handle(LinePriced e) => netByCategory[e.Category] = netByCategory.GetValueOrDefault(e.Category) + e.NetCents;
    public void Handle(OrderCompleted e) => Orders++;
}

// Keeps a record of what was sent to customers.
public sealed class AuditTrail : IHandle<ReceiptIssued>
{
    public long ReceiptCharacters { get; private set; }
    public void Handle(ReceiptIssued e) => ReceiptCharacters += e.Length;
}

// ---------------------------------------------------------------- the daily report

public sealed record ReportRow(string Country, int Hour, string Category, long NetCents, long TaxCents);

public static class DailyReport
{
    public static string Build(List<ProcessedOrder> orders)
    {
        var rows = orders.SelectMany(o => o.Lines.Select(l => new ReportRow(o.Country, o.Hour, l.Category, l.NetCents, l.TaxCents)));

        string report = "By category\n";
        foreach (var category in rows.Select(r => r.Category).Distinct().OrderBy(c => c, StringComparer.Ordinal))
            report += $"  {category,-10} net {Money.Format(rows.Where(r => r.Category == category).Sum(r => r.NetCents)),12}" +
                      $"  tax {Money.Format(rows.Where(r => r.Category == category).Sum(r => r.TaxCents)),11}\n";

        report += "By country\n";
        foreach (var country in rows.Select(r => r.Country).Distinct().OrderBy(c => c, StringComparer.Ordinal))
            report += $"  {country,-10} net {Money.Format(rows.Where(r => r.Country == country).Sum(r => r.NetCents)),12}" +
                      $"  tax {Money.Format(rows.Where(r => r.Country == country).Sum(r => r.TaxCents)),11}\n";

        report += "By hour\n";
        for (int hour = 0; hour < 24; hour++)
            report += $"  {hour:D2}:00      net {Money.Format(rows.Where(r => r.Hour == hour).Sum(r => r.NetCents)),12}" +
                      $"  lines {rows.Count(r => r.Hour == hour),6}\n";

        return report;
    }
}
