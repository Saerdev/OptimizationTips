public static class Solution
{
    public static List<CustomerTotal> GetLifetimeSpend(List<Customer> customers, List<Order> orders)
    {
        var result = new List<CustomerTotal>();

        foreach (var customer in customers)
        {
            // Looks like one line of work. It's actually a loop over *every* order.
            var total = orders
                .Where(o => o.CustomerId == customer.Id)
                .Sum(o => o.Amount);

            result.Add(new CustomerTotal(customer.Id, customer.Name, total));
        }

        return result;
    }
}
