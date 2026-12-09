using System.Collections.Concurrent;

public static class Solution
{
    // Roll up a batch of events into per-campaign stats, using every core.
    public static List<CampaignStats> Rollup(AdEvent[] events)
    {
        // Thread-safe, so every worker can update it directly.
        var stats = new ConcurrentDictionary<int, CampaignStats>();

        Harness.ParallelFor(0, events.Length, i =>
        {
            var e = events[i];
            stats.AddOrUpdate(
                e.CampaignId,
                id => Apply(new CampaignStats(id, 0, 0, 0, 0), e),
                (_, current) => Apply(current, e));
        });

        return [.. stats.Values];
    }

    static CampaignStats Apply(CampaignStats s, AdEvent e) => e.Kind switch
    {
        EventKind.Impression => s with { Impressions = s.Impressions + 1, CostMicros = s.CostMicros + e.CostMicros },
        EventKind.Click => s with { Clicks = s.Clicks + 1, CostMicros = s.CostMicros + e.CostMicros },
        _ => s with { Conversions = s.Conversions + 1, CostMicros = s.CostMicros + e.CostMicros },
    };
}
