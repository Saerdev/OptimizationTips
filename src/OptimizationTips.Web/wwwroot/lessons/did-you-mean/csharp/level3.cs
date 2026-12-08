public static class Solution
{
    public static List<Suggestion> Suggest(string[] terms, string[] queries)
    {
        int longest = 0;
        foreach (var term in terms) longest = Math.Max(longest, term.Length);
        var previous = new int[longest + 2];
        var current = new int[longest + 2];

        var result = new List<Suggestion>(queries.Length);
        foreach (var query in queries)
        {
            string bestTerm = null;
            int bestDistance = Spelling.MaxDistance;
            foreach (var term in terms)
            {
                // Only a term at least as close as the best so far can still win,
                // so the cut-off shrinks as soon as we find something good.
                int limit = bestDistance;
                if (Math.Abs(term.Length - query.Length) > limit) continue;

                int distance = BoundedLevenshtein(query, term, limit, previous, current);
                if (distance > limit) continue;

                if (bestTerm is null || distance < bestDistance || string.CompareOrdinal(term, bestTerm) < 0)
                {
                    bestTerm = term;
                    bestDistance = distance;
                }
            }

            result.Add(bestTerm is null
                ? new Suggestion(query, null, -1)
                : new Suggestion(query, bestTerm, bestDistance));
        }
        return result;
    }

    // The edit distance if it's at most limit, otherwise limit + 1 ("too far").
    // Only the cells within limit of the diagonal can be <= limit, so those are all we fill in.
    static int BoundedLevenshtein(string a, string b, int limit, int[] previous, int[] current)
    {
        int tooFar = limit + 1;

        // Row 0, inside the band. The cell just past the band counts as "too far".
        int last = Math.Min(b.Length, limit);
        for (int j = 0; j <= last; j++) previous[j] = j;
        previous[last + 1] = tooFar;

        for (int i = 1; i <= a.Length; i++)
        {
            int from = Math.Max(1, i - limit);
            int to = Math.Min(b.Length, i + limit);

            // The cell left of the band: the real value in column 0, otherwise "too far".
            current[from - 1] = from == 1 ? i : tooFar;
            int rowBest = current[from - 1];

            char letter = a[i - 1];
            for (int j = from; j <= to; j++)
            {
                int cost = letter == b[j - 1] ? 0 : 1;
                int value = Math.Min(
                    Math.Min(previous[j] + 1, current[j - 1] + 1),
                    previous[j - 1] + cost);
                current[j] = value;
                if (value < rowBest) rowBest = value;
            }
            current[to + 1] = tooFar;

            // Distances never go down along a path through the table. If every cell
            // in this row is already over the limit, the final answer is too: stop.
            if (rowBest > limit) return tooFar;

            (previous, current) = (current, previous);
        }
        return Math.Min(previous[b.Length], tooFar);
    }
}
