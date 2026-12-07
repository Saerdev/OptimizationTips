public static class Solution
{
    public static List<WordCount> TopWords(string text, int count)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        // A view of the same dictionary that accepts a ReadOnlySpan<char> as the key,
        // so a word can be looked up without first turning it into a string.
        var lookup = counts.GetAlternateLookup<ReadOnlySpan<char>>();

        Span<char> word = stackalloc char[64]; // the current word, already lowercased
        int length = 0;

        foreach (char c in text)
        {
            if (c is ' ' or '\n' or ',' or '.' or '!' or '?')
            {
                if (length > 0)
                {
                    // One hash lookup. A string is allocated only the first time a word is seen.
                    ref int n = ref CollectionsMarshal.GetValueRefOrAddDefault(lookup, word.Slice(0, length), out _);
                    n++;
                    length = 0;
                }
                continue;
            }

            if (length == word.Length) // a "word" longer than 64 characters: move to a bigger buffer
            {
                var bigger = new char[word.Length * 2];
                word.CopyTo(bigger);
                word = bigger;
            }
            word[length++] = char.ToLowerInvariant(c);
        }

        if (length > 0) // the text didn't end with a separator
        {
            ref int n = ref CollectionsMarshal.GetValueRefOrAddDefault(lookup, word.Slice(0, length), out _);
            n++;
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
