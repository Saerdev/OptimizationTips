public static class Solution
{
    public static void RemoveCancelled(List<Order> orders)
    {
        // Walking backwards means removing orders[i] only moves items we've already checked,
        // so the index of everything still ahead of us stays valid. No copy, no search.
        for (int i = orders.Count - 1; i >= 0; i--)
        {
            if (orders[i].IsCancelled)
                orders.RemoveAt(i); // still shifts every item after i one slot to the left
        }
    }
}
