// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public sealed class Customer
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
}

public sealed class Order
{
    public int Id { get; init; }
    public int CustomerId { get; init; }
    public decimal Amount { get; init; }
}

public sealed record CustomerTotal(int CustomerId, string Name, decimal LifetimeSpend);

public sealed record Input(List<Customer> Customers, List<Order> Orders);

public static class Harness
{
    // size = number of customers. Each has 10 orders on average (some have none).
    public static Input Setup(int size)
    {
        var random = new Random(42);

        var customers = new List<Customer>(size);
        for (int id = 1; id <= size; id++)
            customers.Add(new Customer { Id = id, Name = $"Customer #{id}" });

        var orders = new List<Order>(size * 10);
        for (int id = 1; id <= size * 10; id++)
        {
            orders.Add(new Order
            {
                Id = id,
                CustomerId = random.Next(1, size + 1),
                Amount = random.Next(500, 50_000) / 100m, // $5.00 to $499.99
            });
        }

        return new Input(customers, orders);
    }

    public static List<CustomerTotal> Execute(Input input) =>
        Solution.GetLifetimeSpend(input.Customers, input.Orders);

    public static string Describe(List<CustomerTotal> totals)
    {
        decimal grandTotal = 0, checksum = 0;
        for (int i = 0; i < totals.Count; i++)
        {
            grandTotal += totals[i].LifetimeSpend;
            checksum += totals[i].LifetimeSpend * (i % 7 + 1) + totals[i].CustomerId;
        }
        return $"{totals.Count} customers, grand total {grandTotal:F2}, " +
               $"first: {totals[0].Name} = {totals[0].LifetimeSpend:F2}, checksum {checksum:F2}";
    }
}
