// The application service the storefront calls. It knows about products, not about storage:
// everything goes through IProductRepository. Only the composition changed: the cache now has a
// size limit, chosen from the traffic, not from the catalog.
public sealed class CatalogService
{
    // Room for the popular products and some of the long tail: 2.5% of the catalog.
    public const int CacheCapacity = 500;

    readonly IProductRepository products;
    readonly CachingProductRepository cache;

    public CatalogService(ProductDatabase database)
    {
        cache = new CachingProductRepository(new DatabaseProductRepository(database), CacheCapacity);
        products = cache;
    }

    public Product GetProduct(int id) =>
        products.GetById(id) ?? throw new KeyNotFoundException($"No product {id}");

    public void UpdateProduct(int id, long priceCents, int stock)
    {
        if (priceCents <= 0) throw new ArgumentOutOfRangeException(nameof(priceCents));
        if (stock < 0) throw new ArgumentOutOfRangeException(nameof(stock));
        products.Update(id, priceCents, stock);
    }

    public int CachedProducts => cache.Count;
}
