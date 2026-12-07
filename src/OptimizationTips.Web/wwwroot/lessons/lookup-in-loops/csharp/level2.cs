public static class Solution
{
    public static List<CustomerTotal> GetLifetimeSpend(List<Customer> customers, List<Order> orders)
    {
        // One pass over the orders builds an index: CustomerId -> that customer's orders.
        ILookup<int, Order> ordersByCustomer = orders.ToLookup(o => o.CustomerId);

        var result = new List<CustomerTotal>();

        foreach (var customer in customers)
        {
            // A hash lookup instead of a scan. A missing key gives an empty sequence, so
            // customers with no orders still get a total of 0.
            var total = ordersByCustomer[customer.Id].Sum(o => o.Amount);

            result.Add(new CustomerTotal(customer.Id, customer.Name, total));
        }

        return result;
    }
}
