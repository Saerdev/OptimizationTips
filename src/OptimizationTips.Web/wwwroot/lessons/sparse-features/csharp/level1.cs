public static class Solution
{
    public static Predictions Classify(Corpus corpus)
    {
        int documents = corpus.Documents.Length, classes = corpus.Weights.Length;
        var predicted = new int[documents];
        var best = new float[documents];

        for (int d = 0; d < documents; d++)
        {
            // Bag of words: one slot per vocabulary term, holding how often it occurs.
            var features = new float[corpus.VocabularySize];
            foreach (int word in corpus.Documents[d]) features[word] += 1;

            // A linear layer: one dot product per class.
            for (int c = 0; c < classes; c++)
            {
                float[] weights = corpus.Weights[c];
                float score = corpus.Bias[c];
                for (int v = 0; v < features.Length; v++)
                    score += features[v] * weights[v];

                if (c == 0 || score > best[d])
                {
                    best[d] = score;
                    predicted[d] = c;
                }
            }
        }
        return new Predictions(predicted, best);
    }
}
