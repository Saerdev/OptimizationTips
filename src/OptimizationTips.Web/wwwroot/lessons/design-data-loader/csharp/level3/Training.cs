// The same linear model, reading each sample's row straight out of the dataset through the
// batch view. The gradient buffer is allocated once and cleared per step.
public sealed class LinearModel(int features)
{
    readonly float[] weights = new float[features];
    readonly float[] grad = new float[features];
    float bias;

    public double TrainStep(Batch batch)
    {
        int rows = batch.Count;
        var w = weights.AsSpan();
        var g = grad.AsSpan();
        g.Clear();
        float gradBias = 0;
        double loss = 0;

        for (int s = 0; s < rows; s++)
        {
            // Slicing the row to the weights' length tells the JIT both spans are the same
            // size, so the two inner loops run without bounds checks.
            var x = batch.Row(s)[..w.Length];
            float prediction = bias;
            for (int f = 0; f < w.Length; f++) prediction += w[f] * x[f];
            float error = prediction - batch.Label(s);
            loss += (double)error * error;
            for (int f = 0; f < g.Length; f++) g[f] += error * x[f];
            gradBias += error;
        }

        float step = Harness.LearningRate / rows;
        for (int f = 0; f < w.Length; f++) w[f] -= step * g[f];
        bias -= step * gradBias;
        return loss;
    }

    public float[] Weights() => [.. weights, bias];
}

public static class Trainer
{
    public static Report Run(Input input)
    {
        var dataset = new TabularDataset(input);
        var loader = new DataLoader(dataset, Harness.BatchSize, Harness.ShuffleSeed);
        var model = new LinearModel(dataset.FeatureCount);

        var losses = new double[Harness.Epochs];
        for (int epoch = 0; epoch < Harness.Epochs; epoch++)
        {
            double total = 0;
            foreach (var batch in loader.Epoch())
                total += model.TrainStep(batch);
            losses[epoch] = total / dataset.Count;
        }
        return new Report(losses, model.Weights());
    }
}
