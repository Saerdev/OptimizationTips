// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public enum TicketStatus { Open, Pending, Resolved, Closed }

public sealed class Ticket
{
    public int Id { get; init; }
    public string Title { get; init; } = "";
    public TicketStatus Status { get; init; }
    public int Priority { get; init; } // 1 (low) to 4 (critical)
    public DateTime LastUpdated { get; init; }
}

public sealed record QueueEntry(int Position, int TicketId, string Title, int Priority, DateTime LastUpdated);

public static class Harness
{
    static readonly string[] Subjects = ["Login fails", "Invoice missing", "App crashes", "Slow search", "Export broken", "Password reset", "Wrong total", "Sync error"];

    // size = number of tickets. About a third are open with priority 3 or 4.
    public static List<Ticket> Setup(int size)
    {
        var random = new Random(42);
        var start = new DateTime(2026, 11, 1);

        var tickets = new List<Ticket>(size);
        for (int id = 1; id <= size; id++)
        {
            tickets.Add(new Ticket
            {
                Id = id,
                Title = $"{Subjects[random.Next(Subjects.Length)]} (#{id})",
                Status = random.Next(10) < 6 ? TicketStatus.Open : (TicketStatus)random.Next(1, 4),
                Priority = random.Next(1, 5),
                // Minute resolution, so some tickets share a timestamp: the tie-breaker matters.
                LastUpdated = start.AddMinutes(random.Next(0, 30 * 24 * 60)),
            });
        }
        return tickets;
    }

    public static List<QueueEntry> Execute(List<Ticket> tickets) => Solution.BuildUrgentQueue(tickets);

    public static string Describe(List<QueueEntry> queue)
    {
        long checksum = 0;
        for (int i = 0; i < queue.Count; i++)
            checksum += (long)queue[i].TicketId * (i % 13 + 1) + queue[i].Position * queue[i].Priority;

        var first = queue[0];
        var last = queue[^1];
        return $"{queue.Count} tickets, checksum {checksum}, " +
               $"first: #{first.TicketId} at {first.LastUpdated:yyyy-MM-dd HH:mm}, " +
               $"last: #{last.TicketId} at {last.LastUpdated:yyyy-MM-dd HH:mm}";
    }
}
