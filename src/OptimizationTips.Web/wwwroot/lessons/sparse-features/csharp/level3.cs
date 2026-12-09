public static class Solution
{
    public static Predictions Classify(Corpus corpus)
    {
        int documents = corpus.Documents.Length, classes = corpus.Weights.Length;

        // 1. All documents as one sparse matrix in CSR form (compressed sparse rows):
        //    document d's non-zeros are indices[offsets[d] .. offsets[d + 1]] (term ids),
        //    with their counts in values[] at the same positions.
        int totalWords = 0;
        foreach (var words in corpus.Documents) totalWords += words.Length;
        var offsets = new int[documents + 1];
        var indices = new int[totalWords]; // room for one entry per word; most documents need far fewer
        var values = new float[totalWords];
        var counts = new int[corpus.VocabularySize]; // scratch: all zeros between documents
        int nonZeros = 0;
        for (int d = 0; d < documents; d++)
        {
            int start = nonZeros;
            foreach (int word in corpus.Documents[d])
            {
                if (counts[word]++ == 0) indices[nonZeros++] = word; // first time we see this word
            }
            for (int k = start; k < nonZeros; k++)
            {
                values[k] = counts[indices[k]];
                counts[indices[k]] = 0; // reset only the slots this document touched
            }
            offsets[d + 1] = nonZeros;
        }

        // 2. Score: walk each document's non-zeros once, updating all class scores.
        var predicted = new int[documents];
        var best = new float[documents];
        Span<float> scores = stackalloc float[classes];
        for (int d = 0; d < documents; d++)
        {
            corpus.Bias.CopyTo(scores);
            for (int k = offsets[d]; k < offsets[d + 1]; k++)
            {
                int term = indices[k];
                float count = values[k];
                for (int c = 0; c < classes; c++) scores[c] += count * corpus.Weights[c][term];
            }

            int bestClass = 0;
            for (int c = 1; c < classes; c++)
                if (scores[c] > scores[bestClass]) bestClass = c;
            predicted[d] = bestClass;
            best[d] = scores[bestClass];
        }
        return new Predictions(predicted, best);
    }
}
