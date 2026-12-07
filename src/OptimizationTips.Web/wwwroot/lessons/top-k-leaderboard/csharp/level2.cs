public static class Solution
{
    public static List<int> TrackCutoffs(List<Score> scores)
    {
        // The list is always sorted (ascending), so a new score only has to be put in its place.
        // We only need the points to answer the question, so that's all we store.
        var sorted = new List<int>(scores.Count);
        var cutoffs = new List<int>(scores.Count);

        foreach (var score in scores)
        {
            // BinarySearch returns the index of an equal value if there is one, otherwise the
            // bitwise complement (~) of the index where the value belongs.
            int index = sorted.BinarySearch(score.Points);
            if (index < 0) index = ~index;
            sorted.Insert(index, score.Points);

            // Ascending order: the 10th best is 10 from the end (or the lowest, if fewer than 10).
            cutoffs.Add(sorted[Math.Max(0, sorted.Count - 10)]);
        }

        return cutoffs;
    }
}
