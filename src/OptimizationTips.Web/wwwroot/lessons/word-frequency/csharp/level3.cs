using System.Buffers;

public static class Solution
{
    // Precomputed once: lets IndexOfAny check many characters at a time (SIMD) instead of one by one.
    static readonly SearchValues<char> Separators = SearchValues.Create(" \n,.!?");

    public static List<WordCount> TopWords(string text, int count)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        // A view of the same dictionary that accepts a ReadOnlySpan<char> as the key,
        // so a word can be looked up without first turning it into a string.
        var lookup = counts.GetAlternateLookup<ReadOnlySpan<char>>();

        Span<char> lower = stackalloc char[64]; // the current word, lowercased
        ReadOnlySpan<char> rest = text;

        while (!rest.IsEmpty)
        {
            // The next word is everything up to the next separator (or the end of the text).
            int end = rest.IndexOfAny(Separators);
            if (end < 0) end = rest.Length;

            if (end > 0)
            {
                ReadOnlySpan<char> word = rest.Slice(0, end); // a view into the text: no copy
                if (word.Length > lower.Length) lower = new char[word.Length]; // rare: a very long "word"
                int length = word.ToLowerInvariant(lower);

                // One hash lookup. A string is allocated only the first time a word is seen.
                ref int n = ref CollectionsMarshal.GetValueRefOrAddDefault(lookup, lower.Slice(0, length), out _);
                n++;
            }

            rest = end < rest.Length ? rest.Slice(end + 1) : default;
        }

        // We only need the best `count` entries, so don't sort all of them: keep a small list
        // of the leaders, best first. Most words lose to the current last place straight away.
        var top = new List<WordCount>(count + 1);
        foreach (var (w, n) in counts)
        {
            if (top.Count == count && !IsBetter(n, w, top[^1])) continue;

            int i = top.Count;
            while (i > 0 && IsBetter(n, w, top[i - 1])) i--;
            top.Insert(i, new WordCount(w, n));
            if (top.Count > count) top.RemoveAt(count);
        }
        return top;
    }

    // More occurrences wins; ties go to the alphabetically first word (ordinal, see below).
    static bool IsBetter(int n, string word, WordCount other) =>
        n > other.Count || (n == other.Count && string.CompareOrdinal(word, other.Word) < 0);
}
