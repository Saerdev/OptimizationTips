// The harness builds the catalog and a morning of storefront traffic, then replays it against
// your CatalogService. It's identical for every level. Setup is not timed; Execute is.

// A product as the database hands it back. Immutable: an update writes a new row, and the next
// load returns a new Product.
public sealed record Product(int Id, string Sku, string Name, string Category, long PriceCents, int Stock);

public enum Operation : byte { Read, Update }

// One call into the catalog service: the storefront reading a product (product pages, listings,
// the cart), or the stock feed writing a new price and stock level.
public readonly record struct Request(Operation Kind, int ProductId, long PriceCents, int Stock);

public struct ProductRow
{
    public string Sku, Name, Category;
    public long PriceCents;
    public int Stock;
}

// The "database". A real one is a network round trip away: parse the query, find the row, send it
// back, turn it into an object (hundreds of microseconds in production). Here it's modelled as a few
// microseconds of CPU work per query, so the browser can run it, and every query costs the same.
public sealed class ProductDatabase
{
    const int QueryCost = 5_000;
    readonly ProductRow[] rows;
    public int Loads, Writes;
    public uint WireChecksum; // what the simulated round trips computed (keeps the work from being optimized away)

    public ProductDatabase(ProductRow[] initialRows) => rows = (ProductRow[])initialRows.Clone();

    public int Count => rows.Length;

    public Product Load(int id)
    {
        Loads++;
        RoundTrip(id);
        ref readonly var row = ref rows[id - 1];
        return new Product(id, row.Sku, row.Name, row.Category, row.PriceCents, row.Stock);
    }

    public void Update(int id, long priceCents, int stock)
    {
        Writes++;
        RoundTrip(id);
        rows[id - 1].PriceCents = priceCents;
        rows[id - 1].Stock = stock;
    }

    void RoundTrip(int id)
    {
        uint h = (uint)id ^ 0x9E3779B9u;
        for (int i = 0; i < QueryCost; i++) h = (h ^ (h >> 15)) * 2246822519u + (uint)i;
        WireChecksum ^= h;
    }
}

public sealed record Input(ProductRow[] Catalog, Request[] Requests);

public sealed record ReadSummary(int Reads, int Updates, long PriceTotalCents, long StockTotal, long Checksum);

public static class Harness
{
    public const int CatalogSize = 20_000;
    public const int PopularProducts = 400;   // homepage, deals, top sellers of each category

    // size = number of requests to the catalog service in one busy morning.
    public static Input Setup(int size)
    {
        var random = new Random(42);
        string[] categories = ["Shoes", "Jackets", "Bags", "Kitchen", "Garden", "Toys", "Books", "Audio", "Lighting", "Sports"];
        var catalog = new ProductRow[CatalogSize];
        for (int i = 0; i < CatalogSize; i++)
        {
            var category = categories[random.Next(categories.Length)];
            catalog[i] = new ProductRow
            {
                Sku = $"SKU-{i + 1:D6}",
                Name = $"{category} item {i + 1}",
                Category = category,
                PriceCents = random.Next(499, 49_999),
                Stock = random.Next(0, 500),
            };
        }

        // The popular products are spread through the catalog, and their traffic is very uneven
        // (Zipf: the 2nd is read half as often as the 1st, the 3rd a third as often, ...).
        var popular = new int[PopularProducts];
        for (int i = 0; i < popular.Length; i++) popular[i] = random.Next(1, CatalogSize + 1);
        var cumulative = new double[PopularProducts];
        double total = 0;
        for (int i = 0; i < PopularProducts; i++) cumulative[i] = total += 1.0 / (i + 1);

        var requests = new Request[size];
        for (int i = 0; i < size; i++)
        {
            int roll = random.Next(1000);
            if (roll < 10)
            {
                // About 1 request in 100 is the stock feed: a sale or a delivery changes a product's
                // stock (and sometimes its price). A quarter of them are popular products.
                int id = random.Next(4) == 0 ? popular[random.Next(PopularProducts)] : random.Next(1, CatalogSize + 1);
                requests[i] = new Request(Operation.Update, id, random.Next(499, 49_999), random.Next(0, 500));
            }
            else if (roll < 15)
            {
                // Half a percent: search results and old links, anywhere in the catalog.
                requests[i] = new Request(Operation.Read, random.Next(1, CatalogSize + 1), 0, 0);
            }
            else
            {
                int rank = Array.BinarySearch(cumulative, random.NextDouble() * total);
                if (rank < 0) rank = ~rank;
                requests[i] = new Request(Operation.Read, popular[Math.Min(rank, PopularProducts - 1)], 0, 0);
            }
        }
        return new Input(catalog, requests);
    }

    public static ReadSummary Execute(Input input)
    {
        var database = new ProductDatabase(input.Catalog); // a fresh copy: updates don't leak between runs
        var service = new CatalogService(database);

        int reads = 0, updates = 0;
        long prices = 0, stock = 0, checksum = 0;
        foreach (var request in input.Requests)
        {
            if (request.Kind == Operation.Update)
            {
                service.UpdateProduct(request.ProductId, request.PriceCents, request.Stock);
                updates++;
                continue;
            }
            var product = service.GetProduct(request.ProductId);
            reads++;
            prices += product.PriceCents;
            stock += product.Stock;
            checksum = checksum * 31 + product.Id * 7 + product.PriceCents * 3 + product.Stock;
        }

        double hitRate = 1.0 - (double)database.Loads / reads;
        Console.WriteLine($"{reads:N0} reads, {database.Loads:N0} database loads, hit rate {hitRate:P1}, " +
                          $"{service.CachedProducts:N0} products cached at the end");
        return new ReadSummary(reads, updates, prices, stock, checksum);
    }

    public static string Describe(ReadSummary s) =>
        $"{s.Reads} reads, {s.Updates} updates, price total {s.PriceTotalCents / 100m:F2}, " +
        $"stock total {s.StockTotal}, checksum {s.Checksum}";
}
