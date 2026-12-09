public static class Solution
{
    public static Digest BuildDigest(DigestInput input)
    {
        // Lookups built once: blocked senders, and agent id -> position in the agent list.
        var blocked = new HashSet<string>(input.BlockedSenders);
        var agentIndex = new Dictionary<string, int>(input.Agents.Count);
        for (int i = 0; i < input.Agents.Count; i++)
            agentIndex[input.Agents[i].Id] = i;

        var activeByAgent = new int[input.Agents.Count];
        var urgentByAgent = new int[input.Agents.Count];
        var tagCounts = new Dictionary<string, int>();
        var urgentTickets = new List<RawTicket>();
        var waiting = new List<(RawTicket Ticket, int Priority)>();
        int kept = 0, spamRemoved = 0, active = 0, unassigned = 0;

        // One pass over the tickets does everything the original did in separate scans.
        foreach (var raw in input.Tickets)
        {
            if (blocked.Contains(raw.From))
            {
                spamRemoved++; // skipped, never added: nothing to remove later
                continue;
            }
            kept++;
            if (raw.Status == "closed")
                continue;

            active++;
            // TryParse reports a legacy priority with a false, instead of throwing.
            int priority = int.TryParse(raw.Priority, NumberStyles.Integer, CultureInfo.InvariantCulture, out int p) ? p : 3;
            bool isUrgent = priority == 1;
            if (isUrgent)
                urgentTickets.Add(raw);

            if (raw.AgentId == "")
            {
                unassigned++;
                waiting.Add((raw, priority));
            }
            else if (agentIndex.TryGetValue(raw.AgentId, out int a))
            {
                activeByAgent[a]++;
                if (isUrgent)
                    urgentByAgent[a]++;
            }

            if (raw.Tags.Length > 0)
            {
                foreach (var tag in raw.Tags.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    ref int count = ref CollectionsMarshal.GetValueRefOrAddDefault(tagCounts, tag, out _);
                    count++;
                }
            }
        }

        // Build the text in one buffer instead of copying it on every +=.
        var text = new StringBuilder(64 * 1024);
        text.Append("SUPPORT DIGEST\n");
        text.Append(CultureInfo.InvariantCulture,
            $"Active tickets: {active} ({urgentTickets.Count} urgent, {unassigned} unassigned), spam removed: {spamRemoved}\n");

        text.Append("\nWorkload per agent\n");
        for (int i = 0; i < input.Agents.Count; i++)
        {
            var agent = input.Agents[i];
            text.Append(CultureInfo.InvariantCulture,
                $"  {agent.Name,-20} {agent.Team,-12} {activeByAgent[i],4} active {urgentByAgent[i],3} urgent\n");
        }

        text.Append("\nTop tags\n");
        var topTags = tagCounts.ToList();
        topTags.Sort((x, y) => x.Value != y.Value ? y.Value.CompareTo(x.Value) : string.CompareOrdinal(x.Key, y.Key));
        for (int i = 0; i < Math.Min(15, topTags.Count); i++)
            text.Append(CultureInfo.InvariantCulture, $"  {topTags[i].Key,-24} {topTags[i].Value,5}\n");

        text.Append("\nUrgent tickets\n");
        foreach (var ticket in urgentTickets)
        {
            string agentName = agentIndex.TryGetValue(ticket.AgentId, out int a) ? input.Agents[a].Name : "(unassigned)";
            text.Append(CultureInfo.InvariantCulture, $"  {ticket.Id}  {ticket.Subject,-40} {agentName}\n");
        }

        text.Append("\nWaiting for an agent\n");
        foreach (var (ticket, priority) in waiting)
            text.Append(CultureInfo.InvariantCulture, $"  {ticket.Id}  P{priority}  {ticket.Subject,-40} {ticket.From}\n");

        return new Digest(text.ToString(), kept, spamRemoved, unassigned, urgentTickets.Count);
    }
}
