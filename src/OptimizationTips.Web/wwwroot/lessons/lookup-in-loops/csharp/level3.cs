public static class Solution
{
    public static List<CustomerTotal> GetLifetimeSpend(List<Customer> customers, List<Order> orders)
    {
        // We only need a sum per customer, not the orders themselves, so keep running totals.
        // Sizing the dictionary up front avoids rehashing as it grows.
        var totals = new Dictionary<int, decimal>(customers.Count);

        foreach (var order in orders)
        {
            // Gets a reference to the value slot, creating it (as 0) if needed:
            // one hash lookup instead of TryGetValue + an indexer set.
            ref decimal total = ref CollectionsMarshal.GetValueRefOrAddDefault(totals, order.CustomerId, out _);
            total += order.Amount;
        }

        var result = new List<CustomerTotal>(customers.Count);
        foreach (var customer in customers)
        {
            totals.TryGetValue(customer.Id, out var total); // 0 when the customer has no orders
            result.Add(new CustomerTotal(customer.Id, customer.Name, total));
        }

        return result;
    }
}
