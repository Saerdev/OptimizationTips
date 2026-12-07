// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public sealed record Score(string Player, int Points);

public static class Harness
{
    // size = number of scores that arrive during the session, one at a time, in this order.
    public static List<Score> Setup(int size)
    {
        var random = new Random(42);

        var scores = new List<Score>(size);
        for (int i = 0; i < size; i++)
            scores.Add(new Score($"player{random.Next(1, 5_000)}", random.Next(0, 1_000_000)));

        return scores;
    }

    // One cutoff per arrival: the score you had to beat to be in the top 10 at that moment.
    public static List<int> Execute(List<Score> scores) =>
        Solution.TrackCutoffs(scores);

    public static string Describe(List<int> cutoffs)
    {
        long sum = 0, checksum = 0;
        for (int i = 0; i < cutoffs.Count; i++)
        {
            sum += cutoffs[i];
            checksum += (long)cutoffs[i] * (i % 7 + 1);
        }
        return $"{cutoffs.Count} arrivals, cutoff after 10: {cutoffs[Math.Min(9, cutoffs.Count - 1)]}, " +
               $"final cutoff: {cutoffs[^1]}, sum of cutoffs {sum}, checksum {checksum}";
    }
}
