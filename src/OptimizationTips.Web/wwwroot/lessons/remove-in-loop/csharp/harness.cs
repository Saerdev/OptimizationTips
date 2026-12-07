// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public sealed class Order
{
    public int Id { get; init; }
    public int CustomerId { get; init; }
    public decimal Total { get; init; }
    public bool IsCancelled { get; init; }
}

public static class Harness
{
    // The solution edits the list in place, so every timed call needs a fresh copy.
    public const bool MutatesInput = true;

    // size = number of orders in the batch. Roughly 1 in 4 has been cancelled.
    public static List<Order> Setup(int size)
    {
        var random = new Random(42);

        var orders = new List<Order>(size);
        for (int id = 1; id <= size; id++)
        {
            orders.Add(new Order
            {
                Id = id,
                CustomerId = random.Next(1, 5_000),
                Total = random.Next(500, 50_000) / 100m, // $5.00 to $499.99
                IsCancelled = random.Next(100) < 25,
            });
        }

        return orders;
    }

    public static List<Order> Execute(List<Order> orders)
    {
        Solution.RemoveCancelled(orders);
        return orders;
    }

    public static string Describe(List<Order> orders)
    {
        decimal total = 0;
        long checksum = 0;
        int cancelledLeft = 0;
        for (int i = 0; i < orders.Count; i++)
        {
            total += orders[i].Total;
            checksum += (long)orders[i].Id * (i % 7 + 1); // position-weighted: catches reordering
            if (orders[i].IsCancelled) cancelledLeft++;
        }

        return $"{orders.Count} orders left ({cancelledLeft} cancelled), total {total:F2}, " +
               $"first #{orders[0].Id}, last #{orders[^1].Id}, checksum {checksum}";
    }
}
