public static class Solution
{
    static readonly char[] Separators = [' ', '\n', ',', '.', '!', '?'];

    public static List<WordCount> TopWords(string text, int count)
    {
        var words = text.ToLower().Split(Separators, StringSplitOptions.RemoveEmptyEntries);

        // Collect the distinct words...
        var uniqueWords = new List<string>();
        foreach (var word in words)
        {
            if (!uniqueWords.Contains(word)) // a scan of every unique word so far
                uniqueWords.Add(word);
        }

        // ...then count how often each one appears.
        return uniqueWords
            .Select(u => new WordCount(u, words.Count(w => w == u))) // a scan of every word, per unique word
            .OrderByDescending(wc => wc.Count)
            .ThenBy(wc => wc.Word)
            .Take(count)
            .ToList();
    }
}
