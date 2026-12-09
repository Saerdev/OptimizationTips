// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public enum EventKind : byte { Impression, Click, Conversion }

// One ad event from the tracking pipeline. Campaign ids are dense: 0 .. Harness.Campaigns - 1.
public readonly record struct AdEvent(int CampaignId, EventKind Kind, int CostMicros);

// The rollup the dashboards read, per campaign. Cost is in micros (millionths of a euro).
public sealed record CampaignStats(int CampaignId, long Impressions, long Clicks, long Conversions, long CostMicros);

public static class Harness
{
    public const int Campaigns = 2_000;

    // The browser runs C# on a single thread, so there the helpers below run one partition (or one
    // item) after another. Set HOTPATH_SINGLE_THREAD=1 to get the same behaviour natively.
    public static bool SingleThreaded =>
        OperatingSystem.IsBrowser() || Environment.GetEnvironmentVariable("HOTPATH_SINGLE_THREAD") == "1";

    // Runs body(i) for every i in [from, to), in parallel where threads are available (Parallel.For).
    public static void ParallelFor(int from, int to, Action<int> body)
    {
        if (SingleThreaded)
            for (int i = from; i < to; i++) body(i);
        else
            Parallel.For(from, to, body);
    }

    // Runs body(0) .. body(partitions - 1), each on its own worker where threads are available.
    public static void ForEachPartition(int partitions, Action<int> body)
    {
        if (SingleThreaded)
            for (int p = 0; p < partitions; p++) body(p);
        else
            Parallel.For(0, partitions, new ParallelOptions { MaxDegreeOfParallelism = partitions }, body);
    }

    // size = events in this minute's batch. A few big campaigns get most of the traffic:
    // about 2% of impressions are clicked, and about 5% of clicks convert.
    public static AdEvent[] Setup(int size)
    {
        var random = new Random(42);
        var events = new AdEvent[size];
        for (int i = 0; i < size; i++)
        {
            int r = random.Next(100);
            int campaign = r < 40 ? random.Next(10) : r < 80 ? random.Next(200) : random.Next(Campaigns);
            int k = random.Next(1000);
            var kind = k < 980 ? EventKind.Impression : k < 999 ? EventKind.Click : EventKind.Conversion;
            int cost = kind == EventKind.Impression ? random.Next(200, 3_000) : kind == EventKind.Click ? random.Next(50_000, 900_000) : 0;
            events[i] = new AdEvent(campaign, kind, cost);
        }
        return events;
    }

    public static List<CampaignStats> Execute(AdEvent[] events) =>
        Solution.Rollup(events);

    public static string Describe(List<CampaignStats> stats)
    {
        var sorted = stats.OrderBy(s => s.CampaignId).ToList();
        long impressions = 0, clicks = 0, conversions = 0, cost = 0, checksum = 0;
        foreach (var s in sorted)
        {
            impressions += s.Impressions;
            clicks += s.Clicks;
            conversions += s.Conversions;
            cost += s.CostMicros;
            checksum = checksum * 31 + s.CampaignId * 7 + s.Impressions * 3 + s.Clicks * 5 + s.Conversions + s.CostMicros;
        }
        return $"{sorted.Count} campaigns, {impressions} impressions, {clicks} clicks, {conversions} conversions, " +
               $"cost {cost / 1_000_000}.{cost % 1_000_000:D6}, checksum {checksum}";
    }
}
