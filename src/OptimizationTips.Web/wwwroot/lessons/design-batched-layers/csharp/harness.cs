// The harness builds a trained-looking classifier and a set of samples to score, then runs
// inference. It's identical for every level, so the timings compare like with like.
// Setup is not timed; Execute is.

// One fully connected layer: Weights[o * In + i] is the weight from input i to output o
// (one row of In weights per output), Bias[o] is output o's bias.
public sealed record DenseWeights(int In, int Out, float[] Weights, float[] Bias);

// Features: Count samples of FeatureCount floats each, one after the other (row-major).
// The model is Dense(784→128), ReLU, Dense(128→128), ReLU, Dense(128→10).
public sealed record Input(float[] Features, int Count, DenseWeights[] Dense);

public static class Harness
{
    public const int FeatureCount = 784;  // a 28×28 grey-scale scan, flattened
    public const int Classes = 10;
    public static readonly int[] Widths = [FeatureCount, 128, 128, Classes];

    // size = number of samples to score.
    public static Input Setup(int size)
    {
        var random = new Random(42);
        var dense = new DenseWeights[Widths.Length - 1];
        for (int l = 0; l < dense.Length; l++)
        {
            int fanIn = Widths[l], fanOut = Widths[l + 1];
            float scale = MathF.Sqrt(2f / fanIn);
            var w = new float[fanIn * fanOut];
            var b = new float[fanOut];
            for (int i = 0; i < w.Length; i++) w[i] = (float)(random.NextDouble() * 2 - 1) * scale;
            for (int o = 0; o < fanOut; o++) b[o] = (float)(random.NextDouble() * 0.2 - 0.1);
            dense[l] = new DenseWeights(fanIn, fanOut, w, b);
        }

        var features = new float[size * FeatureCount];
        for (int s = 0; s < size; s++)
        {
            int digit = random.Next(Classes);   // samples cluster around one of 10 prototypes
            // Like a real scan, most pixels are blank paper (exactly 0, about 3 in 4) and the
            // rest is ink of varying darkness.
            for (int f = 0; f < FeatureCount; f++)
            {
                float prototype = ((f * 7 + digit * 13) % 17) / 16f;
                float ink = prototype + (float)(random.NextDouble() * 0.3);
                features[s * FeatureCount + f] = prototype < 0.8f ? 0 : ink;
            }
        }
        return new Input(features, size, dense);
    }

    // Returns Count × Classes scores (logits), one row per sample.
    public static float[] Execute(Input input) => Inference.Predict(input);

    public static string Describe(float[] scores)
    {
        var votes = new int[Classes];
        double sum = 0, checksum = 0;
        int count = scores.Length / Classes;
        for (int s = 0; s < count; s++)
        {
            int best = 0;
            for (int c = 0; c < Classes; c++)
            {
                float v = scores[s * Classes + c];
                if (v > scores[s * Classes + best]) best = c;
                sum += v;
                checksum += v * ((s + c) % 7 + 1);
            }
            votes[best]++;
        }
        return $"{count} samples, predicted classes [{string.Join(", ", votes)}], " +
               $"sum of scores {sum:F4}, checksum {checksum:F4}";
    }
}
