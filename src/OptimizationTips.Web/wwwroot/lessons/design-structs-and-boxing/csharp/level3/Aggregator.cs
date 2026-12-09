// The aggregator: a dense table with one slot per possible key, and the samples in flat arrays.

public sealed class MetricsTable
{
    // Per-slot totals, indexed by CallKey.Slot. No dictionary, no Series objects.
    readonly int[] counts = new int[CallKey.SlotCount];
    readonly long[] totalMicros = new long[CallKey.SlotCount];
    readonly int[] maxMicros = new int[CallKey.SlotCount];

    // Every sample in arrival order: which slot it belongs to, and its latency.
    int[] sampleSlots;
    int[] sampleMicros;
    int sampleCount;

    public MetricsTable(int expectedSamples)
    {
        sampleSlots = new int[Math.Max(16, expectedSamples)];
        sampleMicros = new int[sampleSlots.Length];
    }

    // Still generic over the measurement struct, still never boxed.
    public void Record<T>(in T measurement) where T : struct, IMeasurement
    {
        int slot = measurement.Key.Slot;
        int micros = measurement.Latency.Micros;
        if (sampleCount == sampleSlots.Length)
        {
            Array.Resize(ref sampleSlots, sampleCount * 2);
            Array.Resize(ref sampleMicros, sampleCount * 2);
        }
        sampleSlots[sampleCount] = slot;
        sampleMicros[sampleCount] = micros;
        sampleCount++;
        counts[slot]++;
        totalMicros[slot] += micros;
        if (micros > maxMicros[slot]) maxMicros[slot] = micros;
    }

    public List<SummaryRow> Summaries()
    {
        // Group the samples by slot with a counting sort: each slot's samples end up in one
        // contiguous run of a single int[].
        var start = new int[CallKey.SlotCount + 1];
        for (int slot = 0; slot < CallKey.SlotCount; slot++)
            start[slot + 1] = start[slot] + counts[slot];
        var next = (int[])start.Clone();
        var grouped = new int[sampleCount];
        for (int i = 0; i < sampleCount; i++)
            grouped[next[sampleSlots[i]]++] = sampleMicros[i];

        var rows = new List<SummaryRow>();
        for (int slot = 0; slot < CallKey.SlotCount; slot++)
        {
            int count = counts[slot];
            if (count == 0) continue;
            int rank = (int)Math.Ceiling(count * 0.95) - 1;
            int p95 = Select(grouped, start[slot], start[slot] + count - 1, start[slot] + rank);
            var key = CallKey.FromSlot(slot);
            rows.Add(new SummaryRow(key.Caller, key.Callee, (int)key.StatusClass, count, totalMicros[slot] / count, p95, maxMicros[slot]));
        }
        return rows;
    }

    // The p95 is one rank, not a full order: quickselect partitions values[lo..hi] around a pivot
    // and keeps only the side that holds index k. Linear time on average instead of n log n.
    static int Select(int[] values, int lo, int hi, int k)
    {
        while (lo < hi)
        {
            int pivot = values[lo + (hi - lo) / 2];
            int i = lo, j = hi;
            while (i <= j)
            {
                while (values[i] < pivot) i++;
                while (values[j] > pivot) j--;
                if (i <= j)
                {
                    int t = values[i];
                    values[i] = values[j];
                    values[j] = t;
                    i++;
                    j--;
                }
            }
            if (k <= j) hi = j;
            else if (k >= i) lo = i;
            else return values[k];
        }
        return values[k];
    }
}

public static class Metrics
{
    public static List<SummaryRow> Summarize(CallLog[] logs)
    {
        var table = new MetricsTable(logs.Length);
        foreach (var log in logs)
            table.Record(new CallMeasurement(log));
        return table.Summaries();
    }
}
