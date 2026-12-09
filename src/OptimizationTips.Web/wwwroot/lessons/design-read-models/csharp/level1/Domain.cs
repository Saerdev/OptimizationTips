// The domain model: orders are the only place order data lives, and every change goes through
// them, so the rules (no shipping twice, no refunding more than was paid) hold everywhere.
// Derived values like Total and Refunded are computed from the facts, never stored twice.

public enum OrderStatus { Placed, Shipped }

public sealed class Customer
{
    public int Id { get; init; }
    public string Name { get; init; }
    public string Region { get; init; }
}

public sealed record OrderLine(string Sku, int Quantity, decimal UnitPrice)
{
    public decimal Amount => Quantity * UnitPrice;
}

public sealed record Refund(decimal Amount, string Reason, DateTime At);

public sealed class Order
{
    readonly List<Refund> _refunds = [];

    public Order(int id, Customer customer, IEnumerable<OrderLine> lines, DateTime placedAt)
    {
        Id = id;
        Customer = customer;
        Lines = lines.ToList();
        PlacedAt = placedAt;
    }

    public int Id { get; }
    public Customer Customer { get; }
    public IReadOnlyList<OrderLine> Lines { get; }
    public DateTime PlacedAt { get; }
    public OrderStatus Status { get; private set; } = OrderStatus.Placed;
    public DateTime? ShippedAt { get; private set; }
    public IReadOnlyList<Refund> Refunds => _refunds;

    public decimal Total => Lines.Sum(l => l.Amount);
    public decimal Refunded => _refunds.Sum(r => r.Amount);

    public void Ship(DateTime at)
    {
        if (Status != OrderStatus.Placed) throw new InvalidOperationException($"Order {Id} was already shipped.");
        Status = OrderStatus.Shipped;
        ShippedAt = at;
    }

    public void Refund(decimal amount, string reason, DateTime at)
    {
        if (amount <= 0 || amount > Total - Refunded)
            throw new InvalidOperationException($"Order {Id} can't be refunded {amount}.");
        _refunds.Add(new Refund(amount, reason, at));
    }
}

// All orders, and the one place that applies events to them.
public sealed class OrderBook
{
    readonly Dictionary<int, Customer> _customers;
    readonly Dictionary<int, Order> _orders = [];

    public OrderBook(IEnumerable<CustomerData> customers) =>
        _customers = customers.ToDictionary(c => c.Id, c => new Customer { Id = c.Id, Name = c.Name, Region = c.Region });

    public IEnumerable<Order> Orders => _orders.Values;

    public Order Find(int id) => _orders[id];

    public void Apply(DomainEvent e)
    {
        switch (e)
        {
            case OrderPlaced p:
                _orders.Add(p.OrderId, new Order(p.OrderId, _customers[p.CustomerId],
                    p.Lines.Select(l => new OrderLine(l.Sku, l.Quantity, l.UnitPrice)), p.At));
                break;
            case OrderShipped s:
                _orders[s.OrderId].Ship(s.At);
                break;
            case OrderRefunded r:
                _orders[r.OrderId].Refund(r.Amount, r.Reason, r.At);
                break;
        }
    }
}
