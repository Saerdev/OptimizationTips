public static class Solution
{
    public static double[] RollingAverage(List<Sample> samples, long windowMs)
    {
        var averages = new double[samples.Count];

        for (int i = 0; i < samples.Count; i++)
        {
            long start = samples[i].TimestampMs - windowMs;

            // The samples are in time order, so the window is the run of samples just before
            // this one. Walk backwards and stop at the first sample that's too old.
            long sum = 0;
            int j = i;
            while (j >= 0 && samples[j].TimestampMs > start)
            {
                sum += samples[j].LatencyMs;
                j--;
            }

            int count = i - j;
            averages[i] = (double)sum / count;
        }

        return averages;
    }
}
