public interface IProductRepository
{
    Product GetById(int id);
    void Update(int id, long priceCents, int stock);
}

// The only class that talks to the database. One query per call, always fresh data.
public sealed class DatabaseProductRepository(ProductDatabase database) : IProductRepository
{
    public Product GetById(int id) =>
        id >= 1 && id <= database.Count ? database.Load(id) : null;

    public void Update(int id, long priceCents, int stock) =>
        database.Update(id, priceCents, stock);
}

// A decorator: same interface, wraps the real repository, remembers what it loaded.
// Any write might make a cached product stale, so a write empties the whole cache.
public sealed class CachingProductRepository(IProductRepository inner) : IProductRepository
{
    readonly Dictionary<int, Product> cache = new();

    public int Count => cache.Count;

    public Product GetById(int id)
    {
        if (cache.TryGetValue(id, out var product)) return product;
        product = inner.GetById(id);
        if (product != null) cache[id] = product;
        return product;
    }

    public void Update(int id, long priceCents, int stock)
    {
        inner.Update(id, priceCents, stock);
        cache.Clear(); // simple and always correct: nothing stale can survive a write
    }
}
