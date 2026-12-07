// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public sealed record WordCount(string Word, int Count);

public static class Harness
{
    // The words people actually use most in reviews. The rest of the vocabulary is a long tail of
    // rarer words (product names, typos, ...), generated below from syllables.
    static readonly string[] CommonWords =
    [
        "the", "and", "i", "it", "a", "to", "is", "was", "this", "for", "my", "great", "product",
        "not", "but", "with", "very", "of", "in", "good", "delivery", "fast", "quality", "love",
        "would", "recommend", "price", "after", "works", "again", "order", "arrived", "box", "just",
        "like", "really", "use", "than", "one", "day", "time", "item", "bought", "easy", "so", "well",
        "perfect", "better", "worth", "money", "size", "broke", "cheap", "nice", "happy", "service",
        "customer", "week", "return", "packaging", "expected", "battery", "screen", "color", "small",
    ];

    static readonly string[] Syllables =
    [
        "ba", "be", "bo", "ca", "co", "da", "de", "di", "fa", "fo", "ga", "go", "ha", "ka", "ki", "la",
        "le", "li", "lo", "ma", "me", "mi", "mo", "na", "ne", "no", "pa", "pe", "po", "ra", "re", "ri",
        "ro", "sa", "se", "si", "so", "ta", "te", "ti", "to", "va", "ve", "vi", "za", "zo", "ex", "on",
    ];

    const int VocabularySize = 2_000;

    // size = number of reviews, about 16 words each.
    public static string Setup(int size)
    {
        var random = new Random(42);

        // Build the vocabulary: common words first, then unique made-up words.
        var vocabulary = new List<string>(CommonWords);
        var seen = new HashSet<string>(CommonWords);
        while (vocabulary.Count < VocabularySize)
        {
            var syllableCount = random.Next(2, 5);
            var word = "";
            for (int p = 0; p < syllableCount; p++) word += Syllables[random.Next(Syllables.Length)];
            if (seen.Add(word)) vocabulary.Add(word);
        }

        // Zipf-like: the word at rank r is picked with weight 1 / (r + 1).
        var cumulative = new double[vocabulary.Count];
        double sum = 0;
        for (int r = 0; r < cumulative.Length; r++)
        {
            sum += 1.0 / (r + 1);
            cumulative[r] = sum;
        }

        string NextWord()
        {
            var target = random.NextDouble() * sum;
            int lo = 0, hi = cumulative.Length - 1;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (cumulative[mid] < target) lo = mid + 1; else hi = mid;
            }
            return vocabulary[lo];
        }

        var text = new StringBuilder();
        for (int review = 0; review < size; review++)
        {
            int sentences = random.Next(1, 4);
            for (int s = 0; s < sentences; s++)
            {
                int words = random.Next(4, 13);
                for (int w = 0; w < words; w++)
                {
                    var word = NextWord();
                    if (w == 0 || word == "i")
                        word = char.ToUpperInvariant(word[0]) + word.Substring(1); // "Great", "I"
                    text.Append(word);
                    if (w < words - 1)
                        text.Append(random.Next(12) == 0 ? ", " : " ");
                }

                int end = random.Next(10);
                text.Append(end < 6 ? '.' : end < 9 ? '!' : '?');
                text.Append(s < sentences - 1 ? ' ' : '\n');
            }
        }

        return text.ToString();
    }

    public static List<WordCount> Execute(string text) => Solution.TopWords(text, 10);

    public static string Describe(List<WordCount> top) =>
        $"top {top.Count}: " + string.Join(", ", top.Select(w => $"{w.Word}={w.Count}"));
}
