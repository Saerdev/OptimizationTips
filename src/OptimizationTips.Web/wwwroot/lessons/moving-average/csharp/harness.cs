// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// One finished request: when it completed (milliseconds since the start of the chart) and how long it took.
public sealed record Sample(long TimestampMs, int LatencyMs);

public static class Harness
{
    // The chart shows the average latency over the 5 minutes up to and including each request.
    public const long WindowMs = 5 * 60 * 1000;

    // size = number of requests, already in time order. They arrive about once a second on
    // average, so a 5-minute window holds roughly 300 of them.
    public static List<Sample> Setup(int size)
    {
        var random = new Random(42);

        var samples = new List<Sample>(size);
        long timestamp = 0;
        for (int i = 0; i < size; i++)
        {
            timestamp += random.Next(1, 2_000);           // strictly increasing: no two requests at the same ms
            int latency = random.Next(20, 120);           // a healthy request
            if (random.Next(100) < 2)
                latency += random.Next(500, 3_000);       // ...and the occasional slow one
            samples.Add(new Sample(timestamp, latency));
        }

        return samples;
    }

    // One value per request: the rolling average latency at that moment.
    public static double[] Execute(List<Sample> samples) =>
        Solution.RollingAverage(samples, WindowMs);

    public static string Describe(double[] averages)
    {
        // Every level divides the same whole-number sum by the same count, so the doubles are
        // bit-for-bit identical. Rounding to 6 decimals keeps the summary readable anyway.
        double sum = 0, checksum = 0, peak = 0;
        for (int i = 0; i < averages.Length; i++)
        {
            double value = Math.Round(averages[i], 6);
            sum += value;
            checksum += value * (i % 7 + 1);
            peak = Math.Max(peak, value);
        }
        return $"{averages.Length} points, first: {averages[0]:F3} ms, last: {averages[^1]:F3} ms, " +
               $"peak: {peak:F3} ms, sum {sum:F3}, checksum {checksum:F3}";
    }
}
