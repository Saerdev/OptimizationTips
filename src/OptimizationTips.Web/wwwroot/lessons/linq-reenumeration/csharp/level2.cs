public static class Solution
{
    public static List<QueueEntry> BuildUrgentQueue(List<Ticket> tickets)
    {
        // The filter now runs once and its results are stored...
        List<Ticket> open = tickets
            .Where(t => t.Status == TicketStatus.Open && t.Priority >= 3)
            .ToList();

        // ...but everything after the last ToList() is still a recipe.
        var urgent = open
            .OrderByDescending(t => t.LastUpdated)
            .ThenBy(t => t.Id);

        var queue = new List<QueueEntry>();

        // Count() is now cheap (the list knows its size), but ElementAt(i) still re-sorts every time.
        for (int i = 0; i < urgent.Count(); i++)
        {
            var ticket = urgent.ElementAt(i);
            queue.Add(new QueueEntry(i + 1, ticket.Id, ticket.Title, ticket.Priority, ticket.LastUpdated));
        }

        return queue;
    }
}
