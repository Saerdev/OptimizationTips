public static class Solution
{
    public static List<QueueEntry> BuildUrgentQueue(List<Ticket> tickets)
    {
        // ToList() runs the query exactly once and keeps the results.
        List<Ticket> urgent = tickets
            .Where(t => t.Status == TicketStatus.Open && t.Priority >= 3)
            .OrderByDescending(t => t.LastUpdated)
            .ThenBy(t => t.Id)
            .ToList();

        var queue = new List<QueueEntry>(urgent.Count);
        int position = 1;
        foreach (var ticket in urgent)
            queue.Add(new QueueEntry(position++, ticket.Id, ticket.Title, ticket.Priority, ticket.LastUpdated));

        return queue;
    }
}
