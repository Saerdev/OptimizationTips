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
