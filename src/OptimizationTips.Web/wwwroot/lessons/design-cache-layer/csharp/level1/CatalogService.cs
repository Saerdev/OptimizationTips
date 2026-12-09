// The application service the storefront calls. It knows about products, not about storage:
// everything goes through IProductRepository.
public sealed class CatalogService
{
    readonly IProductRepository products;

    public CatalogService(ProductDatabase database)
    {
        products = new DatabaseProductRepository(database);
    }

    public Product GetProduct(int id) =>
        products.GetById(id) ?? throw new KeyNotFoundException($"No product {id}");

    public void UpdateProduct(int id, long priceCents, int stock)
    {
        if (priceCents <= 0) throw new ArgumentOutOfRangeException(nameof(priceCents));
        if (stock < 0) throw new ArgumentOutOfRangeException(nameof(stock));
        products.Update(id, priceCents, stock);
    }

    // Nothing is cached: every read is a database query.
    public int CachedProducts => 0;
}
