public static class Solution
{
    public static double[] RollingAverage(List<Sample> samples, long windowMs)
    {
        var averages = new double[samples.Count];

        // The window is samples[oldest..i]. Both ends only ever move forward, so each sample
        // is added to the sum once (when it enters) and subtracted once (when it leaves).
        long sum = 0;
        int oldest = 0;

        for (int i = 0; i < samples.Count; i++)
        {
            long start = samples[i].TimestampMs - windowMs;

            // The new sample enters the window...
            sum += samples[i].LatencyMs;

            // ...and anything that's now more than 5 minutes old leaves it.
            while (samples[oldest].TimestampMs <= start)
            {
                sum -= samples[oldest].LatencyMs;
                oldest++;
            }

            int count = i - oldest + 1;
            averages[i] = (double)sum / count;
        }

        return averages;
    }
}
