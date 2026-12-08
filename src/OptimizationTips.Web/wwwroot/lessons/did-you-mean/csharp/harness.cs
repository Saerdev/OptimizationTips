// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public static class Spelling
{
    // Only suggest a term that is at most this many single-letter edits away from the query.
    public const int MaxDistance = 2;
}

// Terms: the product catalog's search terms, all different, lowercase a-z, 4 to 14 letters.
// Queries: what people typed into the search box.
public sealed record SearchBatch(string[] Terms, string[] Queries);

// The closest term to the query (fewest edits; on a tie, the first in ordinal order),
// or Term = null and Distance = -1 when nothing is within Spelling.MaxDistance.
public sealed record Suggestion(string Query, string Term, int Distance);

public static class Harness
{
    const int QueryCount = 100;
    const int TypoCount = 90; // the other 10 are made-up words, which usually match nothing

    static readonly string[] Onsets = ["b", "c", "d", "f", "g", "h", "k", "l", "m", "n", "p", "r", "s", "t", "v", "w", "z", "br", "ch", "cl", "cr", "dr", "fl", "gr", "pl", "pr", "sh", "sl", "st", "tr"];
    static readonly string[] Vowels = ["a", "e", "i", "o", "u", "a", "e", "o", "ai", "ea", "ee", "io", "oo", "ou"];
    static readonly string[] Codas = ["", "", "", "n", "r", "s", "t", "l", "m", "x", "ck", "nd", "st"];

    // size = number of catalog terms. Every run searches the same 100 queries.
    public static SearchBatch Setup(int size)
    {
        var random = new Random(42);

        var seen = new HashSet<string>();
        var terms = new string[size];
        for (int i = 0; i < size; i++)
        {
            string word;
            do word = MakeWord(random);
            while (!seen.Add(word));
            terms[i] = word;
        }

        var queries = new string[QueryCount];
        for (int i = 0; i < TypoCount; i++)
        {
            // Take a real term and make one or two typing mistakes in it.
            var chars = new List<char>(terms[random.Next(size)]);
            int mistakes = random.Next(1, 3);
            for (int m = 0; m < mistakes; m++)
            {
                int at = random.Next(chars.Count);
                switch (random.Next(4))
                {
                    case 0: chars[at] = (char)('a' + random.Next(26)); break;          // wrong key
                    case 1: chars.Insert(at, (char)('a' + random.Next(26))); break;    // extra key
                    case 2: if (chars.Count > 3) chars.RemoveAt(at); break;            // missed key
                    default:                                                           // swapped keys
                        if (at + 1 < chars.Count) (chars[at], chars[at + 1]) = (chars[at + 1], chars[at]);
                        break;
                }
            }
            queries[i] = new string(chars.ToArray());
        }
        for (int i = TypoCount; i < QueryCount; i++)
        {
            string word;
            do word = MakeWord(random);
            while (seen.Contains(word));
            queries[i] = word;
        }

        return new SearchBatch(terms, queries);
    }

    // One to four syllables, like "brastoon" or "kealmix".
    static string MakeWord(Random random)
    {
        var word = new StringBuilder();
        while (true)
        {
            word.Clear();
            int syllables = random.Next(1, 5);
            for (int s = 0; s < syllables; s++)
            {
                word.Append(Onsets[random.Next(Onsets.Length)]);
                word.Append(Vowels[random.Next(Vowels.Length)]);
                word.Append(Codas[random.Next(Codas.Length)]);
            }
            if (word.Length >= 4 && word.Length <= 14)
                return word.ToString();
        }
    }

    public static List<Suggestion> Execute(SearchBatch batch) =>
        Solution.Suggest(batch.Terms, batch.Queries);

    public static string Describe(List<Suggestion> suggestions)
    {
        var byDistance = new int[Spelling.MaxDistance + 1];
        int found = 0;
        long checksum = 0;
        Suggestion example = null;
        for (int i = 0; i < suggestions.Count; i++)
        {
            var s = suggestions[i];
            if (s.Term is null) continue;
            found++;
            byDistance[s.Distance]++;
            if (example is null && s.Distance == Spelling.MaxDistance) example = s;
            checksum += (i + 1) * (HashTerm(s.Term) + s.Distance);
        }
        return $"{suggestions.Count} queries, {found} suggestions " +
               $"({byDistance[0]} exact, {byDistance[1]} at distance 1, {byDistance[2]} at distance 2), " +
               $"{suggestions.Count - found} with no match, " +
               (example is null ? "" : $"e.g. \"{example.Query}\" → \"{example.Term}\", ") +
               $"checksum {checksum}";
    }

    // A fixed hash (string.GetHashCode changes every run), so the checksum is repeatable.
    static long HashTerm(string term)
    {
        long hash = 0;
        foreach (char c in term) hash = (hash * 31 + c) % 1_000_000_007;
        return hash;
    }
}
