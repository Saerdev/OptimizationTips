// The harness builds the test data and calls your Solution. It's identical for the starting code and
// the reference, so the timings compare like with like. Setup is not timed; Execute is.

// A ticket as the helpdesk API returns it: every field is a string, exactly as stored.
public sealed class RawTicket
{
    public string Id { get; init; } = "";        // "T-0012345"
    public string Subject { get; init; } = "";
    public string From { get; init; } = "";      // the customer's email address
    public string AgentId { get; init; } = "";   // "A-0042", or "" if nobody picked it up yet
    public string Priority { get; init; } = "";  // "1".."4" (1 = urgent); tickets migrated from the old
                                                 // helpdesk say "High", "Normal", "P2" or nothing at all
    public string Status { get; init; } = "";    // "open", "pending" or "closed"
    public string Tags { get; init; } = "";      // "billing-refund;mobile-login", may be ""
}

public sealed class Agent
{
    public string Id { get; init; } = "";        // "A-0042"
    public string Name { get; init; } = "";
    public string Team { get; init; } = "";
}

// Tickets updated in the last 7 days, the support agents, and the senders the spam filter blocks.
public sealed record DigestInput(List<RawTicket> Tickets, List<Agent> Agents, List<string> BlockedSenders);

// The digest mailed to every team lead at 7:00, plus the numbers for the summary line.
public sealed record Digest(string Text, int Kept, int SpamRemoved, int Unassigned, int Urgent);

public static class Harness
{
    static readonly string[] Products = ["billing", "mobile", "web", "api", "invoices", "payroll", "reports", "sso",
        "export", "import", "search", "calendar", "chat", "storage", "email", "sms", "webhooks", "admin", "teams", "audit"];
    static readonly string[] Issues = ["refund", "login", "crash", "slow", "bug", "question", "feature", "outage",
        "upgrade", "cancel", "invoice", "password", "permissions", "sync", "timeout", "data-loss", "limits", "setup",
        "docs", "pricing"];
    static readonly string[] Subjects = ["Can't log in since this morning", "Charged twice for the same month",
        "Export button does nothing", "App crashes when I open settings", "How do I add a second admin?",
        "Webhook deliveries are delayed", "Invoice shows the wrong VAT number", "Feature request: dark mode",
        "Sync stuck at 99%", "Password reset email never arrives", "Reports are very slow today"];
    static readonly string[] FirstNames = ["Ana", "Ben", "Chloe", "Dev", "Emre", "Fatima", "Gus", "Hana", "Ivan",
        "Jade", "Kofi", "Lena", "Mateo", "Nora", "Omar", "Priya", "Quinn", "Rosa", "Sam", "Tariq"];
    static readonly string[] LastNames = ["Adams", "Berg", "Costa", "Dubois", "Eriksen", "Fischer", "Garcia",
        "Haddad", "Ito", "Jansen", "Kowalski", "Lopez", "Moreau", "Novak", "Okafor", "Petrov"];
    static readonly string[] Teams = ["Billing", "Technical", "Onboarding", "Enterprise", "Mobile"];
    static readonly string[] LegacyPriorities = ["High", "Normal", "Low", "P2", "", "Medium", "n/a"];

    // size = tickets updated in the last 7 days. There's one agent per 150 tickets, one blocked sender
    // per 50, about 10% of the tickets are spam, a third came from the old helpdesk with a text
    // priority, and about 1 in 20 is urgent.
    public static DigestInput Setup(int size)
    {
        var random = new Random(42);

        int agentCount = Math.Max(10, size / 150);
        var agents = new List<Agent>(agentCount);
        for (int i = 0; i < agentCount; i++)
        {
            agents.Add(new Agent
            {
                Id = $"A-{i + 1:D4}",
                Name = $"{FirstNames[random.Next(FirstNames.Length)]} {LastNames[random.Next(LastNames.Length)]}",
                Team = Teams[random.Next(Teams.Length)],
            });
        }

        int blockedCount = Math.Max(20, size / 50);
        var blocked = new List<string>(blockedCount);
        for (int i = 0; i < blockedCount; i++)
            blocked.Add($"promo{random.Next(1_000_000)}@deals{random.Next(500)}.example");

        var tickets = new List<RawTicket>(size);
        for (int i = 0; i < size; i++)
        {
            bool spam = random.Next(10) == 0;
            string from = spam
                ? blocked[random.Next(blocked.Count)]
                : $"{FirstNames[random.Next(FirstNames.Length)].ToLowerInvariant()}.{random.Next(100_000)}@customer{random.Next(5000)}.example";

            string priority = random.Next(3) == 0
                ? LegacyPriorities[random.Next(LegacyPriorities.Length)]
                : random.Next(20) == 0 ? "1" : random.Next(2, 5).ToString(CultureInfo.InvariantCulture);

            int s = random.Next(10);
            string status = s < 5 ? "open" : s < 7 ? "pending" : "closed";

            int tagCount = random.Next(4); // 0..3
            var tags = new string[tagCount];
            for (int t = 0; t < tagCount; t++)
                tags[t] = $"{Products[random.Next(Products.Length)]}-{Issues[random.Next(Issues.Length)]}";

            tickets.Add(new RawTicket
            {
                Id = $"T-{1_000_000 + i}",
                Subject = Subjects[random.Next(Subjects.Length)],
                From = from,
                AgentId = random.Next(12) == 0 ? "" : agents[random.Next(agents.Count)].Id,
                Priority = priority,
                Status = status,
                Tags = string.Join(';', tags),
            });
        }

        return new DigestInput(tickets, agents, blocked);
    }

    public static Digest Execute(DigestInput input) => Solution.BuildDigest(input);

    public static string Describe(Digest digest)
    {
        ulong hash = 14695981039346656037;
        foreach (char c in digest.Text)
            hash = (hash ^ c) * 1099511628211;
        return $"{digest.Kept} tickets kept, {digest.SpamRemoved} spam removed, {digest.Unassigned} unassigned, " +
               $"{digest.Urgent} urgent, digest {digest.Text.Length} chars, hash {hash:x16}";
    }
}
