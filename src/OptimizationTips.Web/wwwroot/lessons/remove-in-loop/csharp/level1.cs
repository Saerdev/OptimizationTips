public static class Solution
{
    public static void RemoveCancelled(List<Order> orders)
    {
        // You can't remove items from a list while foreach-ing over it (it throws),
        // so loop over a copy and remove from the original.
        foreach (var order in orders.ToList())
        {
            if (order.IsCancelled)
                orders.Remove(order); // looks like one step: it's a search, then a shift
        }
    }
}
