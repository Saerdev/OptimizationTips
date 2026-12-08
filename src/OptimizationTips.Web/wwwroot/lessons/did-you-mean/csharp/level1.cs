public static class Solution
{
    public static List<Suggestion> Suggest(string[] terms, string[] queries)
    {
        var result = new List<Suggestion>(queries.Length);
        foreach (var query in queries)
        {
            // Score every term, keep the close ones, and take the best (ties: alphabetical).
            var best = terms
                .Select(term => new { Term = term, Distance = Levenshtein(query, term) })
                .Where(match => match.Distance <= Spelling.MaxDistance)
                .OrderBy(match => match.Distance)
                .ThenBy(match => match.Term, StringComparer.Ordinal)
                .FirstOrDefault();

            result.Add(best is null
                ? new Suggestion(query, null, -1)
                : new Suggestion(query, best.Term, best.Distance));
        }
        return result;
    }

    // The textbook algorithm: d[i, j] = the fewest edits that turn
    // the first i letters of a into the first j letters of b.
    static int Levenshtein(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) d[i, 0] = i; // delete all i letters
        for (int j = 0; j <= b.Length; j++) d[0, j] = j; // insert all j letters

        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(
                    Math.Min(d[i - 1, j] + 1,    // delete a letter
                             d[i, j - 1] + 1),   // insert a letter
                    d[i - 1, j - 1] + cost);     // keep or replace a letter
            }
        }
        return d[a.Length, b.Length];
    }
}
