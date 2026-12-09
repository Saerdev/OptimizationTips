// The harness builds the test data and calls your Trainer. It's identical for the starting code
// and the reference, so the timings compare like with like. Setup is not timed; Execute is.

// The starting weights of one dense layer: Weights[i][o] connects input i to output o.
public sealed record DenseInit(double[][] Weights, double[] Bias);

// Everything one training run needs. The network is 16 -> 64 -> 64 -> 4 with ReLU between the
// layers and a softmax cross-entropy loss, trained with mini-batch SGD:
//   - each epoch visits the training samples in a fresh random order: a Fisher-Yates shuffle
//     driven by one new Random(ShuffleSeed) that lives for the whole run,
//   - each batch adds up the gradients of its samples (in order), then every parameter moves by
//     -LearningRate / (samples in the batch) * its gradient.
public sealed record TrainingJob(
    double[][] TrainFeatures, int[] TrainLabels,
    double[][] TestFeatures, int[] TestLabels,
    DenseInit[] Layers, int Classes,
    int Epochs, int BatchSize, double LearningRate, int ShuffleSeed);

// The average training loss of every epoch, and how many test samples the trained model gets right.
public sealed record TrainingReport(double[] EpochLosses, int TestCorrect, int TestCount);

public static class Harness
{
    public const int Features = 16;
    public const int Classes = 4;
    public const int TestSamples = 1_000;

    // size = number of training samples.
    public static TrainingJob Setup(int size)
    {
        var random = new Random(42);
        double Normal() => random.NextDouble() + random.NextDouble() + random.NextDouble() + random.NextDouble() - 2;

        // Sensor readings from 4 kinds of machine fault. Each kind has its own typical reading
        // pattern; the readings are noisy, and two of the patterns overlap quite a bit.
        var centers = new double[Classes][];
        for (int c = 0; c < Classes; c++)
        {
            centers[c] = new double[Features];
            for (int f = 0; f < Features; f++) centers[c][f] = 1.2 * Normal();
        }
        for (int f = 0; f < Features; f++) centers[3][f] = 0.6 * centers[3][f] + 0.4 * centers[2][f];

        (double[][] X, int[] Y) Samples(int count)
        {
            var x = new double[count][];
            var y = new int[count];
            for (int i = 0; i < count; i++)
            {
                y[i] = random.Next(Classes);
                x[i] = new double[Features];
                for (int f = 0; f < Features; f++)
                {
                    double v = centers[y[i]][f] + 1.7 * Normal();
                    if (f % 4 == 3) v = v * Math.Abs(v) * 0.5; // a few readings respond non-linearly
                    x[i][f] = Math.Round(v, 3);
                }
            }
            return (x, y);
        }
        var (trainX, trainY) = Samples(size);
        var (testX, testY) = Samples(TestSamples);

        // Starting weights: uniform in ±sqrt(6 / (inputs + outputs)) (Glorot), biases zero.
        int[] widths = [Features, 64, 64, Classes];
        var layers = new DenseInit[widths.Length - 1];
        for (int l = 0; l < layers.Length; l++)
        {
            int inputs = widths[l], outputs = widths[l + 1];
            double limit = Math.Sqrt(6.0 / (inputs + outputs));
            var w = new double[inputs][];
            for (int i = 0; i < inputs; i++)
            {
                w[i] = new double[outputs];
                for (int o = 0; o < outputs; o++) w[i][o] = (random.NextDouble() * 2 - 1) * limit;
            }
            layers[l] = new DenseInit(w, new double[outputs]);
        }

        return new TrainingJob(trainX, trainY, testX, testY, layers, Classes,
            Epochs: 8, BatchSize: 32, LearningRate: 0.05, ShuffleSeed: 7);
    }

    public static TrainingReport Execute(TrainingJob job) => Trainer.Train(job);

    public static string Describe(TrainingReport report)
    {
        string Loss(double v) => v.ToString("F6", CultureInfo.InvariantCulture);
        return $"{report.EpochLosses.Length} epochs, loss {Loss(report.EpochLosses[0])} -> {Loss(report.EpochLosses[^1])}, " +
               $"test accuracy {report.TestCorrect}/{report.TestCount}";
    }
}
