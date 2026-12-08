public static class Solution
{
    public static double[] RollingAverage(List<Sample> samples, long windowMs)
    {
        var averages = new double[samples.Count];

        for (int i = 0; i < samples.Count; i++)
        {
            long end = samples[i].TimestampMs;
            long start = end - windowMs;

            // Average latency of every request in the 5 minutes up to and including this one.
            averages[i] = samples
                .Where(s => s.TimestampMs > start && s.TimestampMs <= end)
                .Average(s => s.LatencyMs);
        }

        return averages;
    }
}
