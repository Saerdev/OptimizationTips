// Reports get their own read-only query object. It asks the database for exactly the columns
// the report needs, joined on the server, and reads them straight into the totals: no entities,
// no identity map, no navigation properties. The write side (OrderRepository, below) is
// unchanged and still loads full entities for the screens that edit orders.

public sealed class SalesQueries
{
    readonly Database _db;

    public SalesQueries(Database db) => _db = db;

    public SalesReport RevenueByRegionAndCategory(DateTime from, DateTime to)
    {
        var totals = new Dictionary<(string Region, string Category), Totals>();
        foreach (var row in _db.SelectSalesLines(from, to)) // one query, rows ordered by order id
        {
            int orderId = (int)row[0];
            var key = ((string)row[1], (string)row[2]);
            int quantity = (int)row[3];
            long amountCents = (long)quantity * (int)row[4] - (int)row[5];

            ref var t = ref CollectionsMarshal.GetValueRefOrAddDefault(totals, key, out _);
            if (t.LastOrderId != orderId) { t.Orders++; t.LastOrderId = orderId; }
            t.Units += quantity;
            t.AmountCents += amountCents;
        }

        var rows = new List<SalesReportRow>(totals.Count);
        foreach (var (key, t) in totals)
            rows.Add(new SalesReportRow(key.Region, key.Category, t.Orders, t.Units, t.AmountCents / 100m));
        rows.Sort((a, b) =>
        {
            int c = string.CompareOrdinal(a.Region, b.Region);
            return c != 0 ? c : string.CompareOrdinal(a.Category, b.Category);
        });
        return new SalesReport(from, to, rows);
    }

    struct Totals
    {
        public int Orders, LastOrderId;
        public long Units, AmountCents;
    }
}

// The use case asks the read side, not the domain model.
public static class SalesReportService
{
    public static SalesReport Run(Database db, DateTime from, DateTime to) =>
        new SalesQueries(db).RevenueByRegionAndCategory(from, to);
}

// ---------------------------------------------------------------- the write side, as in level 2


public sealed class OrderRepository : IEntityLoader
{
    readonly Database _db;
    readonly Dictionary<int, Region> _regions = [];
    readonly Dictionary<int, Customer> _customers = [];
    readonly Dictionary<int, Product> _products = [];
    readonly Dictionary<int, IReadOnlyList<OrderLine>> _linesByOrder = [];

    public OrderRepository(Database db) => _db = db;

    public List<Order> GetOrdersPlacedBetween(DateTime from, DateTime to) =>
        _db.SelectOrdersPlacedBetween(from, to).Select(MapOrder).ToList();

    // Orders with their lines, products, customers and regions: five queries, however many orders.
    public List<Order> GetOrdersWithDetailsPlacedBetween(DateTime from, DateTime to)
    {
        var orders = GetOrdersPlacedBetween(from, to);

        var lines = _db.SelectLinesByOrderIds(orders.Select(o => o.Id)).Select(MapLine).ToList();
        foreach (var group in lines.GroupBy(l => l.OrderId))
            _linesByOrder[group.Key] = group.ToList();
        foreach (var order in orders)
            _linesByOrder.TryAdd(order.Id, []);

        LoadMissing(_customers, Table.Customers, orders.Select(o => o.CustomerId), MapCustomer);
        LoadMissing(_regions, Table.Regions, _customers.Values.Select(c => c.RegionId), MapRegion);
        LoadMissing(_products, Table.Products, lines.Select(l => l.ProductId), MapProduct);
        return orders;
    }

    // One "WHERE Id IN (...)" query for every id that isn't in the identity map yet.
    void LoadMissing<T>(Dictionary<int, T> map, Table table, IEnumerable<int> ids, Func<object[], T> mapRow)
    {
        var missing = ids.Where(id => !map.ContainsKey(id)).Distinct().ToList();
        if (missing.Count == 0) return;
        foreach (var row in _db.SelectByIds(table, missing))
            map[(int)row[0]] = mapRow(row);
    }

    // Lazy loading still works for anything a use case didn't ask for up front.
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

    public IReadOnlyList<OrderLine> LoadLines(int orderId)
    {
        if (!_linesByOrder.TryGetValue(orderId, out var lines))
            _linesByOrder[orderId] = lines = _db.SelectLinesByOrderId(orderId).Select(MapLine).ToList();
        return lines;
    }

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
