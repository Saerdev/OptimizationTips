public static class Solution
{
    public static List<QueueEntry> BuildUrgentQueue(List<Ticket> tickets)
    {
        // This doesn't run anything yet. It's a *recipe*: filter, then sort.
        var urgent = tickets
            .Where(t => t.Status == TicketStatus.Open && t.Priority >= 3)
            .OrderByDescending(t => t.LastUpdated)
            .ThenBy(t => t.Id); // tie-breaker, so the order is always the same

        var queue = new List<QueueEntry>();

        // Count() and ElementAt(i) each run the whole recipe again, on every iteration.
        for (int i = 0; i < urgent.Count(); i++)
        {
            var ticket = urgent.ElementAt(i);
            queue.Add(new QueueEntry(i + 1, ticket.Id, ticket.Title, ticket.Priority, ticket.LastUpdated));
        }

        return queue;
    }
}
