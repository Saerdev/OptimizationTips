public static class Solution
{
    // Counters for one campaign: impressions, clicks and conversions by EventKind, then cost.
    const int Fields = 4;
    const int Cost = 3;

    public static List<CampaignStats> Rollup(AdEvent[] events)
    {
        int partitions = Environment.ProcessorCount;
        var local = new long[partitions][];

        Harness.ForEachPartition(partitions, p =>
        {
            int start = (int)((long)events.Length * p / partitions);
            int end = (int)((long)events.Length * (p + 1) / partitions);

            // Campaign ids are dense (0 .. Campaigns-1), so the "dictionary" is an array:
            // campaign c's counters are at c * 4 .. c * 4 + 3. Allocated by, and private to, this partition.
            var totals = new long[Harness.Campaigns * Fields];

            for (int i = start; i < end; i++)
            {
                var e = events[i];
                int at = e.CampaignId * Fields;
                totals[at + (int)e.Kind]++;
                totals[at + Cost] += e.CostMicros;
            }

            local[p] = totals;
        });

        // Merge: add the partitions' arrays element by element.
        var merged = new long[Harness.Campaigns * Fields];
        foreach (var totals in local)
            for (int i = 0; i < merged.Length; i++)
                merged[i] += totals[i];

        var stats = new List<CampaignStats>();
        for (int c = 0; c < Harness.Campaigns; c++)
        {
            int at = c * Fields;
            if (merged[at] + merged[at + 1] + merged[at + 2] == 0) continue; // no events for this campaign
            stats.Add(new CampaignStats(c, merged[at], merged[at + 1], merged[at + 2], merged[at + Cost]));
        }
        return stats;
    }
}
