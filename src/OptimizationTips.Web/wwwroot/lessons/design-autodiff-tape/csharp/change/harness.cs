// CHANGE REQUEST harness: the model now classifies points as inside (+1) or outside (-1) a
// ring, and its output must be squashed into [-1, 1] with tanh. Same Input, same entry point.
// The rest is unchanged: build the data (not timed), train (timed), describe the result.

// Features: Samples rows of 2 values, row-major. Targets: one value per sample.
// InitialWeights: every parameter of the MLP, layer by layer, neuron by neuron:
// the neuron's input weights followed by its bias.
public sealed record Input(double[] Features, double[] Targets, double[] InitialWeights, int Steps)
{
    public int Samples => Targets.Length;
}

// The loss after every step, and the trained weights in the same order as InitialWeights.
public sealed record Report(double[] Losses, double[] Weights);

public static class Harness
{
    public static readonly int[] LayerSizes = [2, 16, 16, 1];   // 2 inputs, two hidden layers, 1 output
    public const int BatchSize = 32;
    public const double LearningRate = 0.05;
    public const int Samples = 1024;

    // size = number of training steps (one mini-batch of 32 samples each).
    public static Input Setup(int size)
    {
        var random = new Random(42);
        var features = new double[Samples * 2];
        var targets = new double[Samples];
        for (int s = 0; s < Samples; s++)
        {
            double x0 = random.NextDouble() * 4 - 2, x1 = random.NextDouble() * 4 - 2;
            features[2 * s] = x0;
            features[2 * s + 1] = x1;
            double r = x0 * x0 + x1 * x1;
            targets[s] = r > 0.8 && r < 2.6 ? 1.0 : -1.0;   // a ring: +1 inside it, -1 outside
        }

        var weights = new List<double>();
        for (int layer = 1; layer < LayerSizes.Length; layer++)
        {
            int fanIn = LayerSizes[layer - 1];
            double scale = 1 / Math.Sqrt(fanIn);
            for (int neuron = 0; neuron < LayerSizes[layer]; neuron++)
            {
                for (int i = 0; i < fanIn; i++) weights.Add((random.NextDouble() * 2 - 1) * scale);
                weights.Add(0.0);   // bias
            }
        }
        return new Input(features, targets, [.. weights], size);
    }

    public static Report Execute(Input input) => Trainer.Run(input);

    public static string Describe(Report report)
    {
        var losses = report.Losses;
        double recent = 0;
        int window = Math.Min(10, losses.Length);
        for (int i = losses.Length - window; i < losses.Length; i++) recent += losses[i];
        double checksum = 0;
        for (int i = 0; i < report.Weights.Length; i++) checksum += report.Weights[i] * (i % 7 + 1);
        return $"{losses.Length} steps, first loss {losses[0]:F9}, last loss {losses[^1]:F9}, " +
               $"mean of last {window} {recent / window:F9}, {report.Weights.Length} weights, checksum {checksum:F9}";
    }
}
