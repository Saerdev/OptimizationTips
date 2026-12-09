// The application service the storefront calls. It knows about products, not about storage:
// everything goes through IProductRepository. The cache is a decorator around the real repository,
// so the service itself didn't change except for how the repository is put together.
public sealed class CatalogService
{
    readonly IProductRepository products;
    readonly CachingProductRepository cache;

    public CatalogService(ProductDatabase database)
    {
        cache = new CachingProductRepository(new DatabaseProductRepository(database));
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
