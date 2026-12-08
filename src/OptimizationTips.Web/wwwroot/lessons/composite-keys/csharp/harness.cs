// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// One line from the point-of-sale feed: a store sold some units of a product.
public readonly record struct Sale(int StoreId, int ProductId, int Quantity);

// What the restock service reports back after processing the feed.
public sealed record RestockReport(int Sales, long UnitsSold, int Restocks, long Checksum);

public static class Catalog
{
    // Store IDs run 1..StoreCount and product IDs 1..ProductCount (dense IDs from the database).
    public const int StoreCount = 20;
    public const int ProductCount = 500;

    // A shelf holds this many units. Every time a (store, product) pair sells another full
    // shelf's worth, the warehouse has to send a restock.
    public const int ShelfSize = 100;
}

public static class Harness
{
    // size = number of sales in the feed, processed in this order.
    public static Sale[] Setup(int size)
    {
        var random = new Random(42);

        var sales = new Sale[size];
        for (int i = 0; i < size; i++)
        {
            // Popular products (low IDs) sell much more often than the long tail.
            double r = random.NextDouble();
            int productId = 1 + (int)(r * r * Catalog.ProductCount);
            sales[i] = new Sale(random.Next(1, Catalog.StoreCount + 1), productId, random.Next(1, 6));
        }

        return sales;
    }

    public static RestockReport Execute(Sale[] sales) =>
        Solution.ProcessSales(sales);

    public static string Describe(RestockReport report) =>
        $"{report.Sales} sales, {report.UnitsSold} units sold, " +
        $"{report.Restocks} restocks triggered, checksum {report.Checksum}";
}
