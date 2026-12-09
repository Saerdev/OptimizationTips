// The repository turns database rows into entities. It keeps an identity map (one object per row
// per unit of work), so the same customer is never loaded twice and every order of that customer
// shares one Customer object. Navigation properties call back into it when they're first read.

public sealed class OrderRepository : IEntityLoader
{
    readonly Database _db;
    readonly Dictionary<int, Region> _regions = [];
    readonly Dictionary<int, Customer> _customers = [];
    readonly Dictionary<int, Product> _products = [];

    public OrderRepository(Database db) => _db = db;

    public List<Order> GetOrdersPlacedBetween(DateTime from, DateTime to) =>
        _db.SelectOrdersPlacedBetween(from, to).Select(MapOrder).ToList();

    public Region LoadRegion(int id)
    {
        if (!_regions.TryGetValue(id, out var region))
            _regions[id] = region = MapRegion(_db.SelectById(Table.Regions, id));
        return region;
    }

    public Customer LoadCustomer(int id)
    {
        if (!_customers.TryGetValue(id, out var customer))
            _customers[id] = customer = MapCustomer(_db.SelectById(Table.Customers, id));
        return customer;
    }

    public Product LoadProduct(int id)
    {
        if (!_products.TryGetValue(id, out var product))
            _products[id] = product = MapProduct(_db.SelectById(Table.Products, id));
        return product;
    }

    public IReadOnlyList<OrderLine> LoadLines(int orderId) =>
        _db.SelectLinesByOrderId(orderId).Select(MapLine).ToList();

    // ------------------------------------------------------------ row -> entity mapping

    static Region MapRegion(object[] row) => new()
    {
        Id = (int)row[0], Name = (string)row[1], Currency = (string)row[2],
    };

    Customer MapCustomer(object[] row) => new(this)
    {
        Id = (int)row[0], Name = (string)row[1], Email = (string)row[2], Phone = (string)row[3],
        RegionId = (int)row[4], CustomerSince = (DateTime)row[5],
    };

    static Product MapProduct(object[] row) => new()
    {
        Id = (int)row[0], Sku = (string)row[1], Name = (string)row[2], Category = (string)row[3],
        Description = (string)row[4], PriceCents = (int)row[5],
    };

    Order MapOrder(object[] row) => new(this)
    {
        Id = (int)row[0], Number = (string)row[1], CustomerId = (int)row[2], PlacedAt = (DateTime)row[3],
        Status = (string)row[4], ShipTo = (string)row[5], Notes = (string)row[6],
    };

    OrderLine MapLine(object[] row) => new(this)
    {
        Id = (int)row[0], OrderId = (int)row[1], ProductId = (int)row[2], Quantity = (int)row[3],
        UnitPriceCents = (int)row[4], DiscountCents = (int)row[5],
    };
}

// The use case: revenue per region and product category for one quarter. It only talks to the
// domain model, so it reads exactly like the business question.
public static class SalesReportService
{
    public static SalesReport Run(Database db, DateTime from, DateTime to)
    {
        var repository = new OrderRepository(db);
        var orders = repository.GetOrdersPlacedBetween(from, to);

        var rows = orders
            .SelectMany(order => order.Lines.Select(line => (order, line)))
            .GroupBy(x => (Region: x.order.Customer.Region.Name, x.line.Product.Category))
            .Select(g => new SalesReportRow(
                g.Key.Region,
                g.Key.Category,
                g.Select(x => x.order.Id).Distinct().Count(),
                g.Sum(x => (long)x.line.Quantity),
                g.Sum(x => x.line.AmountCents) / 100m))
            .OrderBy(r => r.Region, StringComparer.Ordinal)
            .ThenBy(r => r.Category, StringComparer.Ordinal)
            .ToList();

        return new SalesReport(from, to, rows);
    }
}
