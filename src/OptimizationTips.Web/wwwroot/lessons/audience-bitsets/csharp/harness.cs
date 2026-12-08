// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// A saved user segment, e.g. "Lives in the EU". UserIds come from whichever service owns the
// segment, in no particular order, and each ID appears at most once.
public sealed record Segment(string Name, int[] UserIds);

// A candidate campaign: its audience is the users who are in ALL of these segments.
public sealed record Campaign(string Name, int[] SegmentIndexes);

public sealed record AudienceData(int UserCount, Segment[] Segments, Campaign[] Campaigns);

public static class Harness
{
    // Segment name and the share of users in it, in per mille (600 = 60%).
    static readonly (string Name, int PerMille)[] SegmentDefinitions =
    [
        ("Has the mobile app", 600),
        ("Newsletter subscriber", 500),
        ("Logged in this week", 450),
        ("Opened an email in the last 30 days", 350),
        ("Lives in the EU", 300),
        ("Lives in North America", 250),
        ("Bought something in the last 90 days", 200),
        ("Used a discount code", 150),
        ("On a free trial", 120),
        ("Abandoned a cart", 100),
        ("Has a premium plan", 80),
        ("Left a review", 50),
        ("Churn risk", 40),
        ("Referred a friend", 30),
        ("Enterprise account", 20),
        ("Beta tester", 10),
    ];

    public const int CampaignCount = 1200;

    // size = number of users. User IDs run 1..size. Each campaign ANDs 2 to 4 segments.
    public static AudienceData Setup(int size)
    {
        var random = new Random(42);

        var segments = new Segment[SegmentDefinitions.Length];
        for (int s = 0; s < segments.Length; s++)
        {
            var (name, perMille) = SegmentDefinitions[s];
            var ids = new List<int>();
            for (int id = 1; id <= size; id++)
            {
                if (random.Next(1000) < perMille)
                    ids.Add(id);
            }

            // Each service exports its segment in its own order: shuffle.
            var userIds = ids.ToArray();
            for (int i = userIds.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (userIds[i], userIds[j]) = (userIds[j], userIds[i]);
            }
            segments[s] = new Segment(name, userIds);
        }

        var campaigns = new Campaign[CampaignCount];
        for (int c = 0; c < campaigns.Length; c++)
        {
            int segmentCount = random.Next(2, 5);
            var picked = new List<int>();
            while (picked.Count < segmentCount)
            {
                int index = random.Next(segments.Length);
                if (!picked.Contains(index))
                    picked.Add(index);
            }
            campaigns[c] = new Campaign($"Campaign #{c + 1}", picked.ToArray());
        }

        return new AudienceData(size, segments, campaigns);
    }

    // One audience size per campaign, in campaign order.
    public static int[] Execute(AudienceData data) =>
        Solution.CountAudiences(data);

    public static string Describe(int[] counts)
    {
        int largest = 0, smallest = 0, empty = 0;
        long total = 0, checksum = 0;
        for (int i = 0; i < counts.Length; i++)
        {
            if (counts[i] > counts[largest]) largest = i;
            if (counts[i] < counts[smallest]) smallest = i;
            if (counts[i] == 0) empty++;
            total += counts[i];
            checksum += (long)counts[i] * (i % 7 + 1);
        }
        return $"{counts.Length} campaigns, {total} users in total, " +
               $"largest: campaign #{largest + 1} with {counts[largest]} users, " +
               $"smallest: campaign #{smallest + 1} with {counts[smallest]} users, " +
               $"{empty} empty, checksum {checksum}";
    }
}
