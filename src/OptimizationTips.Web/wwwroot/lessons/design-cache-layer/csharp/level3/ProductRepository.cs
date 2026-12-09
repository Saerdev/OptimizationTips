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

// The same decorator, now with a size limit and precise invalidation: a write evicts the one
// product it changed, and when the cache is full the least recently used product makes room.
public sealed class CachingProductRepository(IProductRepository inner, int capacity) : IProductRepository
{
    readonly LruCache<int, Product> cache = new(capacity);

    public int Count => cache.Count;

    public Product GetById(int id)
    {
        if (cache.TryGet(id, out var product)) return product;
        product = inner.GetById(id);
        if (product != null) cache.Set(id, product);
        return product;
    }

    public void Update(int id, long priceCents, int stock)
    {
        inner.Update(id, priceCents, stock);
        cache.Remove(id); // only this product changed; everything else stays valid
    }
}

// Least-recently-used cache: a dictionary finds an entry, a linked list keeps them in order of use
// (most recent at the front). Every operation is O(1).
public sealed class LruCache<TKey, TValue>
{
    readonly int capacity;
    readonly Dictionary<TKey, LinkedListNode<(TKey Key, TValue Value)>> map;
    readonly LinkedList<(TKey Key, TValue Value)> order = new();

    public LruCache(int capacity)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        this.capacity = capacity;
        map = new Dictionary<TKey, LinkedListNode<(TKey, TValue)>>(capacity);
    }

    public int Count => map.Count;

    public bool TryGet(TKey key, out TValue value)
    {
        if (map.TryGetValue(key, out var node))
        {
            if (node != order.First) { order.Remove(node); order.AddFirst(node); } // now the most recent
            value = node.Value.Value;
            return true;
        }
        value = default;
        return false;
    }

    public void Set(TKey key, TValue value)
    {
        if (map.TryGetValue(key, out var node))
        {
            node.Value = (key, value);
            order.Remove(node);
            order.AddFirst(node);
            return;
        }
        if (map.Count == capacity)
        {
            var oldest = order.Last;   // least recently used
            order.RemoveLast();
            map.Remove(oldest.Value.Key);
        }
        map[key] = order.AddFirst((key, value));
    }

    public bool Remove(TKey key)
    {
        if (!map.Remove(key, out var node)) return false;
        order.Remove(node);
        return true;
    }
}
