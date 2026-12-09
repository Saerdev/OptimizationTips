public static class Solution
{
    public static Predictions Classify(Corpus corpus)
    {
        int documents = corpus.Documents.Length, classes = corpus.Weights.Length;
        var predicted = new int[documents];
        var best = new float[documents];
        var scores = new float[classes];

        for (int d = 0; d < documents; d++)
        {
            // Only the words that occur: term id -> count.
            var features = new Dictionary<int, float>();
            foreach (int word in corpus.Documents[d])
                features[word] = features.GetValueOrDefault(word) + 1;

            // Every term that isn't in the dictionary is zero and adds nothing: skip them all.
            for (int c = 0; c < classes; c++) scores[c] = corpus.Bias[c];
            foreach (var (term, count) in features)
                for (int c = 0; c < classes; c++)
                    scores[c] += count * corpus.Weights[c][term];

            for (int c = 0; c < classes; c++)
            {
                if (c == 0 || scores[c] > best[d])
                {
                    best[d] = scores[c];
                    predicted[d] = c;
                }
            }
        }
        return new Predictions(predicted, best);
    }
}
