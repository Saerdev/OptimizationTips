public static class Solution
{
    static readonly char[] Separators = [' ', '\n', ',', '.', '!', '?'];

    public static List<WordCount> TopWords(string text, int count)
    {
        var words = text.ToLower().Split(Separators, StringSplitOptions.RemoveEmptyEntries);

        // One pass: each word is a hash lookup, not a scan.
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var word in words)
        {
            counts.TryGetValue(word, out int n); // n is 0 the first time we see a word
            counts[word] = n + 1;
        }

        return counts
            .OrderByDescending(pair => pair.Value)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Take(count)
            .Select(pair => new WordCount(pair.Key, pair.Value))
            .ToList();
    }
}
