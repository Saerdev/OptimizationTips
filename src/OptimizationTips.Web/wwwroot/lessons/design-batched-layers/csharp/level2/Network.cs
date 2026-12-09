// The same sequential model, fed a batch of samples at a time.
public sealed class Sequential(IReadOnlyList<ILayer> layers)
{
    public Matrix Forward(Matrix batch)
    {
        var x = batch;
        foreach (var layer in layers)
            x = layer.Forward(x);
        return x;
    }

    // Dense, ReLU, Dense, ReLU, ..., Dense.
    public static Sequential From(DenseWeights[] dense, int maxBatch)
    {
        var layers = new List<ILayer>();
        for (int l = 0; l < dense.Length; l++)
        {
            layers.Add(new Dense(dense[l], maxBatch));
            if (l < dense.Length - 1) layers.Add(new Relu(dense[l].Out, maxBatch));
        }
        return new Sequential(layers);
    }
}

public static class Inference
{
    public const int BatchSize = 64;

    // Scores the samples 64 at a time.
    public static float[] Predict(Input input)
    {
        int features = Harness.FeatureCount, classes = Harness.Classes;
        var model = Sequential.From(input.Dense, BatchSize);
        var batch = new Matrix(BatchSize, features);
        var scores = new float[input.Count * classes];

        for (int start = 0; start < input.Count; start += BatchSize)
        {
            batch.Rows = Math.Min(BatchSize, input.Count - start);
            // Row-major in, row-major out: both copies are one contiguous block.
            input.Features.AsSpan(start * features, batch.Rows * features).CopyTo(batch.Data);
            var output = model.Forward(batch);
            output.Data.AsSpan(0, batch.Rows * classes).CopyTo(scores.AsSpan(start * classes));
        }
        return scores;
    }
}
