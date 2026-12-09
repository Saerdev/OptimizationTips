public static class Solution
{
    // Mutable running totals, private to one partition, so no locking is needed.
    struct Totals
    {
        public long Impressions, Clicks, Conversions, CostMicros;
    }

    public static List<CampaignStats> Rollup(AdEvent[] events)
    {
        // One contiguous slice of the events per core, each with its own dictionary.
        int partitions = Environment.ProcessorCount;
        var local = new Dictionary<int, Totals>[partitions];

        Harness.ForEachPartition(partitions, p =>
        {
            int start = (int)((long)events.Length * p / partitions);
            int end = (int)((long)events.Length * (p + 1) / partitions);
            var totals = new Dictionary<int, Totals>();

            for (int i = start; i < end; i++)
            {
                var e = events[i];
                ref var t = ref CollectionsMarshal.GetValueRefOrAddDefault(totals, e.CampaignId, out _);
                switch (e.Kind)
                {
                    case EventKind.Impression: t.Impressions++; break;
                    case EventKind.Click: t.Clicks++; break;
                    default: t.Conversions++; break;
                }
                t.CostMicros += e.CostMicros;
            }

            local[p] = totals; // each partition writes only its own slot, once
        });

        // Merge on one thread, after every partition has finished. Integer sums: order doesn't matter.
        var merged = new Dictionary<int, Totals>();
        foreach (var totals in local)
            foreach (var (campaign, t) in totals)
            {
                ref var m = ref CollectionsMarshal.GetValueRefOrAddDefault(merged, campaign, out _);
                m.Impressions += t.Impressions;
                m.Clicks += t.Clicks;
                m.Conversions += t.Conversions;
                m.CostMicros += t.CostMicros;
            }

        return [.. merged.Select(kv => new CampaignStats(kv.Key, kv.Value.Impressions, kv.Value.Clicks, kv.Value.Conversions, kv.Value.CostMicros))];
    }
}
