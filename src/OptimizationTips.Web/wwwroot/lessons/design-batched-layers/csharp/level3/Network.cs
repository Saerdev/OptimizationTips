// The same sequential model. Each ReLU is now part of the Dense layer before it, so the model
// is three layers instead of five.
public sealed class Sequential(IReadOnlyList<ILayer> layers)
{
    public Batch Forward(Batch batch)
    {
        var x = batch;
        foreach (var layer in layers)
            x = layer.Forward(x);
        return x;
    }

    // Dense + ReLU, Dense + ReLU, ..., Dense.
    public static Sequential From(DenseWeights[] dense, int maxBatch)
    {
        var layers = new List<ILayer>();
        for (int l = 0; l < dense.Length; l++)
            layers.Add(new Dense(dense[l], relu: l < dense.Length - 1, maxBatch));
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
        var batch = new Batch(BatchSize, features);
        var scores = new float[input.Count * classes];

        for (int start = 0; start < input.Count; start += BatchSize)
        {
            batch.Rows = Math.Min(BatchSize, input.Count - start);
            input.Features.AsSpan(start * features, batch.Rows * features).CopyTo(batch.Data);
            for (int s = 0; s < batch.Rows; s++)
                batch.ListNonzeros(s);   // the blank pixels drop out here

            // The last layer's rows are padded to 16 columns: copy the first 10 of each.
            var output = model.Forward(batch);
            for (int s = 0; s < batch.Rows; s++)
                output.Data.AsSpan(s * output.Cols, classes).CopyTo(scores.AsSpan((start + s) * classes));
        }
        return scores;
    }
}
