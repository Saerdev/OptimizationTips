public static class Solution
{
    public static List<Suggestion> Suggest(string[] terms, string[] queries)
    {
        // Two rows of the table, allocated once and reused for every pair.
        int longest = 0;
        foreach (var term in terms) longest = Math.Max(longest, term.Length);
        var previous = new int[longest + 1];
        var current = new int[longest + 1];

        var result = new List<Suggestion>(queries.Length);
        foreach (var query in queries)
        {
            string bestTerm = null;
            int bestDistance = int.MaxValue;
            foreach (var term in terms)
            {
                // Every edit changes the length by at most 1, so this term can't be close enough.
                if (Math.Abs(term.Length - query.Length) > Spelling.MaxDistance) continue;

                int distance = Levenshtein(query, term, previous, current);
                if (distance > Spelling.MaxDistance) continue;

                if (distance < bestDistance ||
                    (distance == bestDistance && string.CompareOrdinal(term, bestTerm) < 0))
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

    // Same table as level 1, but each row only needs the row above it.
    static int Levenshtein(string a, string b, int[] previous, int[] current)
    {
        for (int j = 0; j <= b.Length; j++) previous[j] = j;

        for (int i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            char letter = a[i - 1];
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = letter == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(
                    Math.Min(previous[j] + 1, current[j - 1] + 1),
                    previous[j - 1] + cost);
            }
            (previous, current) = (current, previous);
        }
        return previous[b.Length]; // after the last swap, "previous" holds the final row
    }
}
