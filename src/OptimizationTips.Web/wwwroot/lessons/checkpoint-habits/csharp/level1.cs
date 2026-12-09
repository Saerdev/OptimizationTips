public static class Solution
{
    public sealed class Ticket
    {
        public string Id { get; init; }
        public string Subject { get; init; }
        public string From { get; init; }
        public string AgentId { get; init; }
        public int Priority { get; init; }       // 1 = urgent .. 4 = low
        public string Status { get; init; }
        public List<string> Tags { get; init; }
    }

    public sealed class TagCount
    {
        public string Tag { get; init; }
        public int Count { get; set; }
    }

    public static Digest BuildDigest(DigestInput input)
    {
        // 1. Turn the API's strings into tickets we can work with.
        var tickets = new List<Ticket>();
        foreach (var raw in input.Tickets)
        {
            tickets.Add(new Ticket
            {
                Id = raw.Id,
                Subject = raw.Subject,
                From = raw.From,
                AgentId = raw.AgentId,
                Priority = ParsePriority(raw.Priority),
                Status = raw.Status,
                Tags = raw.Tags.Split(';', StringSplitOptions.RemoveEmptyEntries).ToList(),
            });
        }

        // 2. Drop spam. You can't Remove() inside a foreach over the same list, so loop over a copy.
        int spamRemoved = 0;
        foreach (var ticket in tickets.ToList())
        {
            if (input.BlockedSenders.Contains(ticket.From))
            {
                tickets.Remove(ticket);
                spamRemoved++;
            }
        }

        // 3. The tickets the digest is about: everything that isn't closed yet.
        var active = tickets.Where(t => t.Status != "closed");
        var urgent = active.Where(t => t.Priority == 1);
        int unassigned = active.Count(t => t.AgentId == "");

        string text = "SUPPORT DIGEST\n";
        text += $"Active tickets: {active.Count()} ({urgent.Count()} urgent, {unassigned} unassigned), spam removed: {spamRemoved}\n";

        // 4. Workload per agent, in the order the team leads are used to.
        text += "\nWorkload per agent\n";
        foreach (var agent in input.Agents)
        {
            int open = active.Count(t => t.AgentId == agent.Id);
            int agentUrgent = urgent.Count(t => t.AgentId == agent.Id);
            text += $"  {agent.Name,-20} {agent.Team,-12} {open,4} active {agentUrgent,3} urgent\n";
        }

        // 5. The most common tags on active tickets.
        var tagCounts = new List<TagCount>();
        foreach (var ticket in active)
        {
            foreach (var tag in ticket.Tags)
            {
                var entry = tagCounts.Find(c => c.Tag == tag);
                if (entry == null)
                    tagCounts.Add(new TagCount { Tag = tag, Count = 1 });
                else
                    entry.Count++;
            }
        }
        text += "\nTop tags\n";
        foreach (var entry in tagCounts.OrderByDescending(c => c.Count).ThenBy(c => c.Tag, StringComparer.Ordinal).Take(15))
            text += $"  {entry.Tag,-24} {entry.Count,5}\n";

        // 6. Every urgent ticket, with the agent who has it.
        text += "\nUrgent tickets\n";
        foreach (var ticket in urgent)
        {
            var agent = input.Agents.Find(a => a.Id == ticket.AgentId);
            text += $"  {ticket.Id}  {ticket.Subject,-40} {agent?.Name ?? "(unassigned)"}\n";
        }

        // 7. Tickets nobody has picked up yet, so the leads can hand them out first thing.
        text += "\nWaiting for an agent\n";
        foreach (var ticket in active.Where(t => t.AgentId == ""))
            text += $"  {ticket.Id}  P{ticket.Priority}  {ticket.Subject,-40} {ticket.From}\n";

        return new Digest(text, tickets.Count, spamRemoved, unassigned, urgent.Count());
    }

    static int ParsePriority(string value)
    {
        try
        {
            return int.Parse(value, CultureInfo.InvariantCulture);
        }
        catch (FormatException)
        {
            return 3; // the old helpdesk's "High", "Normal", "P2"... aren't mapped yet: treat as normal
        }
    }
}
