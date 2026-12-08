using System.Numerics;

public static class Solution
{
    public static List<Suggestion> Suggest(string[] terms, string[] queries)
    {
        // One pass to prepare the catalog: group the terms by length, and give each one a
        // 32-bit "which letters does it use" mask (bit c & 31 is set for every letter c).
        int longest = 0;
        foreach (var term in terms) longest = Math.Max(longest, term.Length);

        var start = new int[longest + 2]; // terms of length n are byLength[start[n]..start[n + 1])
        foreach (var term in terms) start[term.Length + 1]++;
        for (int n = 1; n <= longest + 1; n++) start[n] += start[n - 1];

        var byLength = new string[terms.Length];
        var masks = new int[terms.Length];
        var next = (int[])start.Clone();
        foreach (var term in terms)
        {
            int at = next[term.Length]++;
            byLength[at] = term;
            masks[at] = LetterMask(term);
        }

        var previous = new int[longest + 2];
        var current = new int[longest + 2];

        var result = new List<Suggestion>(queries.Length);
        foreach (var query in queries)
        {
            int queryMask = LetterMask(query);
            string bestTerm = null;
            int bestDistance = Spelling.MaxDistance;

            // Same length first (where most typos land), then 1 longer/shorter, then 2.
            // A good match found early shrinks the limit, and the outer lengths get skipped.
            for (int offset = 0; offset <= bestDistance; offset++)
            {
                for (int side = 0; side < (offset == 0 ? 1 : 2); side++)
                {
                    int length = side == 0 ? query.Length + offset : query.Length - offset;
                    if (length < 1 || length > longest) continue;

                    for (int t = start[length]; t < start[length + 1]; t++)
                    {
                        int limit = bestDistance;
                        if (offset > limit) break;

                        // Each edit adds or removes at most one letter from the set of letters
                        // used, so a term using many different letters can't be close.
                        if (BitOperations.PopCount((uint)(masks[t] ^ queryMask)) > 2 * limit) continue;

                        string term = byLength[t];
                        int distance = BoundedLevenshtein(query, term, limit, previous, current);
                        if (distance > limit) continue;

                        if (bestTerm is null || distance < bestDistance || string.CompareOrdinal(term, bestTerm) < 0)
                        {
                            bestTerm = term;
                            bestDistance = distance;
                        }
                    }
                }
            }

            result.Add(bestTerm is null
                ? new Suggestion(query, null, -1)
                : new Suggestion(query, bestTerm, bestDistance));
        }
        return result;
    }

    static int LetterMask(string word)
    {
        int mask = 0;
        foreach (char c in word) mask |= 1 << (c & 31);
        return mask;
    }

    // Level 3's banded table with the early exit, unchanged.
    static int BoundedLevenshtein(string a, string b, int limit, int[] previous, int[] current)
    {
        int tooFar = limit + 1;

        int last = Math.Min(b.Length, limit);
        for (int j = 0; j <= last; j++) previous[j] = j;
        previous[last + 1] = tooFar;

        for (int i = 1; i <= a.Length; i++)
        {
            int from = Math.Max(1, i - limit);
            int to = Math.Min(b.Length, i + limit);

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

            if (rowBest > limit) return tooFar;

            (previous, current) = (current, previous);
        }
        return Math.Min(previous[b.Length], tooFar);
    }
}
