public static class Solution
{
    public static void RemoveCancelled(List<Order> orders)
    {
        // One pass: every order we keep is moved at most once, straight to its final slot,
        // then the leftover tail is cleared in one go.
        orders.RemoveAll(o => o.IsCancelled);
    }
}
