// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// Support tickets, already tokenized: each document is the list of its words as vocabulary ids
// (a word that appears three times appears three times in the list).
//
// The model is a linear bag-of-words classifier over 8 queues (billing, shipping, ...):
//     score[c] = Bias[c] + sum over every vocabulary term v of count(v in document) * Weights[c][v]
// and the predicted queue is the one with the highest score (the lowest index on a tie).
//
// The weights are stored quantized to steps of 1/256 (like an 8-bit model). That also makes every
// score exact in a float, whatever order the terms are added in, so all levels agree to the last bit.
public sealed record Corpus(int[][] Documents, int VocabularySize, float[][] Weights, float[] Bias);

// The predicted queue and its score, for every document.
public sealed record Predictions(int[] Classes, float[] Scores);

public static class Harness
{
    public const int VocabularySize = 50_000;
    public const int Classes = 8;

    // size = number of documents.
    public static Corpus Setup(int size)
    {
        var random = new Random(42);

        // Every queue has 300 topic words ("refund", "invoice", "tracking", ...) with strong weights;
        // every other word carries a little noise.
        const int TopicWords = 300;
        var topics = new int[Classes][];
        var weights = new float[Classes][];
        for (int c = 0; c < Classes; c++)
        {
            weights[c] = new float[VocabularySize];
            for (int v = 0; v < VocabularySize; v++) weights[c][v] = random.Next(-16, 17) / 256f;
            topics[c] = new int[TopicWords];
            for (int t = 0; t < TopicWords; t++)
            {
                int word = random.Next(100, 20_000);
                topics[c][t] = word;
                weights[c][word] = random.Next(64, 257) / 256f;
            }
        }
        var bias = new float[Classes];
        for (int c = 0; c < Classes; c++) bias[c] = random.Next(-64, 65) / 256f;

        // Word frequencies follow Zipf's law: word number r is used about 1/r as often as the most
        // common one. A ticket has 40 to 400 words, and about one in six is a topic word of its queue.
        var cumulative = new double[VocabularySize];
        double total = 0;
        for (int v = 0; v < VocabularySize; v++) cumulative[v] = total += 1.0 / (v + 1);
        var documents = new int[size][];
        for (int d = 0; d < size; d++)
        {
            int queue = random.Next(Classes);
            var words = new int[random.Next(40, 401)];
            for (int i = 0; i < words.Length; i++)
            {
                if (random.Next(6) == 0)
                {
                    words[i] = topics[queue][random.Next(TopicWords)];
                    continue;
                }
                int v = Array.BinarySearch(cumulative, random.NextDouble() * total);
                words[i] = Math.Min(v < 0 ? ~v : v, VocabularySize - 1);
            }
            documents[d] = words;
        }
        return new Corpus(documents, VocabularySize, weights, bias);
    }

    public static Predictions Execute(Corpus corpus) => Solution.Classify(corpus);

    public static string Describe(Predictions result)
    {
        var perClass = new int[Classes];
        long checksum = 0;
        double scoreSum = 0;
        for (int d = 0; d < result.Classes.Length; d++)
        {
            perClass[result.Classes[d]]++;
            checksum = (checksum * 31 + result.Classes[d] + 1) % 1_000_000_007;
            scoreSum += result.Scores[d];
        }
        return $"{result.Classes.Length} documents, per queue [{string.Join(", ", perClass)}], " +
               $"score sum {scoreSum.ToString("F4", CultureInfo.InvariantCulture)}, " +
               $"first score {result.Scores[0].ToString("R", CultureInfo.InvariantCulture)}, checksum {checksum}";
    }
}
