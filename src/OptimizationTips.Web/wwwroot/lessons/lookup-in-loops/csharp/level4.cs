public static class Solution
{
    public static List<CustomerTotal> GetLifetimeSpend(List<Customer> customers, List<Order> orders)
    {
        // Database identity columns give small, dense IDs (1, 2, 3, ...). When that's true,
        // the ID can index an array directly: no hashing, no buckets, just an offset.
        int maxId = 0;
        foreach (var customer in customers)
            maxId = Math.Max(maxId, customer.Id);

        var totals = new decimal[maxId + 1];

        // Iterating a span skips List<T>'s per-item version checks.
        foreach (var order in CollectionsMarshal.AsSpan(orders))
        {
            if ((uint)order.CustomerId < (uint)totals.Length) // ignore orders for unknown customers
                totals[order.CustomerId] += order.Amount;
        }

        var result = new List<CustomerTotal>(customers.Count);
        foreach (var customer in CollectionsMarshal.AsSpan(customers))
            result.Add(new CustomerTotal(customer.Id, customer.Name, totals[customer.Id]));

        return result;
    }
}
