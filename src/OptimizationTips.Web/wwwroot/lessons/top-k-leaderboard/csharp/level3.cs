public static class Solution
{
    const int TopCount = 10;

    public static List<int> TrackCutoffs(List<Score> scores)
    {
        // A min-heap that only ever holds the 10 best scores. Its smallest element, the one
        // Peek() returns, is exactly the cutoff: the 10th best score so far.
        var top = new PriorityQueue<int, int>(TopCount);
        var cutoffs = new List<int>(scores.Count);

        foreach (var score in scores)
        {
            int points = score.Points;

            if (top.Count < TopCount)
                top.Enqueue(points, points);           // still filling up the top 10
            else if (points > top.Peek())
                top.DequeueEnqueue(points, points);    // knock out the current 10th place
            // else: not good enough for the top 10. One comparison and we're done.

            cutoffs.Add(top.Peek());
        }

        return cutoffs;
    }
}
