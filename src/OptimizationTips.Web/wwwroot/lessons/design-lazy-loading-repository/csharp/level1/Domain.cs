// The domain model. Entities expose their relationships as navigation properties, so use cases
// can write order.Customer.Region.Name and order.Lines without knowing how the data is stored.
// Related entities are loaded lazily, the first time a property is read, like an ORM's
// lazy-loading proxies.

public sealed class Region
{
    public int Id { get; init; }
    public string Name { get; init; }
    public string Currency { get; init; }
}

public sealed class Customer
{
    readonly IEntityLoader _loader;
    Region _region;

    public Customer(IEntityLoader loader) => _loader = loader;

    public int Id { get; init; }
    public string Name { get; init; }
    public string Email { get; init; }
    public string Phone { get; init; }
    public int RegionId { get; init; }
    public DateTime CustomerSince { get; init; }

    public Region Region => _region ??= _loader.LoadRegion(RegionId);
}

public sealed class Product
{
    public int Id { get; init; }
    public string Sku { get; init; }
    public string Name { get; init; }
    public string Category { get; init; }
    public string Description { get; init; }
    public int PriceCents { get; init; }
}

public sealed class OrderLine
{
    readonly IEntityLoader _loader;
    Product _product;

    public OrderLine(IEntityLoader loader) => _loader = loader;

    public int Id { get; init; }
    public int OrderId { get; init; }
    public int ProductId { get; init; }
    public int Quantity { get; init; }
    public int UnitPriceCents { get; init; }
    public int DiscountCents { get; init; }

    public Product Product => _product ??= _loader.LoadProduct(ProductId);

    public long AmountCents => (long)Quantity * UnitPriceCents - DiscountCents;
}

public sealed class Order
{
    readonly IEntityLoader _loader;
    Customer _customer;
    IReadOnlyList<OrderLine> _lines;

    public Order(IEntityLoader loader) => _loader = loader;

    public int Id { get; init; }
    public string Number { get; init; }
    public int CustomerId { get; init; }
    public DateTime PlacedAt { get; init; }
    public string Status { get; init; }
    public string ShipTo { get; init; }
    public string Notes { get; init; }

    public Customer Customer => _customer ??= _loader.LoadCustomer(CustomerId);
    public IReadOnlyList<OrderLine> Lines => _lines ??= _loader.LoadLines(Id);
}

// What the entities call when a navigation property is read for the first time.
public interface IEntityLoader
{
    Region LoadRegion(int id);
    Customer LoadCustomer(int id);
    Product LoadProduct(int id);
    IReadOnlyList<OrderLine> LoadLines(int orderId);
}
