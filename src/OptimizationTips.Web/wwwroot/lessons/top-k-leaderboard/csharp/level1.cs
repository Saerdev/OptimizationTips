public static class Solution
{
    public static List<int> TrackCutoffs(List<Score> scores)
    {
        var all = new List<Score>();
        var cutoffs = new List<int>();

        foreach (var score in scores)
        {
            all.Add(score);

            // Re-rank the whole leaderboard so the top 10 are at the front...
            all = all.OrderByDescending(s => s.Points).ToList();

            // ...then read the 10th place (or the last place while there are fewer than 10).
            cutoffs.Add(all[Math.Min(10, all.Count) - 1].Points);
        }

        return cutoffs;
    }
}
