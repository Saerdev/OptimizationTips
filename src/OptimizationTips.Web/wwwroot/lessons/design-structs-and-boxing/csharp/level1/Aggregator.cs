// The aggregator: record measurements into one series per key, then summarize each series.

public sealed class Series
{
    public List<Latency> Samples { get; } = new();
    public long TotalMicros { get; set; }
    public int MaxMicros { get; set; }
}

public sealed class MetricsAggregator
{
    readonly Dictionary<CallKey, Series> series = new();

    public void Record(IMeasurement measurement)
    {
        CallKey key = measurement.Key;
        if (!series.TryGetValue(key, out var s))
        {
            s = new Series();
            series[key] = s;
        }
        Latency latency = measurement.Latency;
        s.Samples.Add(latency);
        s.TotalMicros += latency.Micros;
        s.MaxMicros = Math.Max(s.MaxMicros, latency.Micros);
    }

    public List<SummaryRow> Summaries()
    {
        var rows = new List<SummaryRow>(series.Count);
        foreach (var (key, s) in series)
        {
            s.Samples.Sort();
            int count = s.Samples.Count;
            int p95 = s.Samples[(int)Math.Ceiling(count * 0.95) - 1].Micros;
            rows.Add(new SummaryRow(key.Caller, key.Callee, (int)key.StatusClass, count, s.TotalMicros / count, p95, s.MaxMicros));
        }
        return rows;
    }
}

public static class Metrics
{
    public static List<SummaryRow> Summarize(CallLog[] logs)
    {
        var aggregator = new MetricsAggregator();
        foreach (var log in logs)
            aggregator.Record(new CallMeasurement(log));
        return aggregator.Summaries();
    }
}
