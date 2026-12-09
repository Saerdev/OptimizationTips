// A linear model trained with mini-batch gradient descent on squared error. The model is
// deliberately simple: this lesson is about feeding it, not about the model.
public sealed class LinearModel(int features)
{
    readonly float[] weights = new float[features];
    float bias;

    // One gradient step on the batch. Returns the batch's sum of squared errors.
    public double TrainStep(Batch batch)
    {
        var x = batch.Features;
        var y = batch.Labels;
        int rows = x.GetLength(0), features = x.GetLength(1);
        var grad = new float[features];
        float gradBias = 0;
        double loss = 0;

        for (int s = 0; s < rows; s++)
        {
            float prediction = bias;
            for (int f = 0; f < features; f++) prediction += weights[f] * x[s, f];
            float error = prediction - y[s];
            loss += (double)error * error;
            for (int f = 0; f < features; f++) grad[f] += error * x[s, f];
            gradBias += error;
        }

        float step = Harness.LearningRate / rows;
        for (int f = 0; f < features; f++) weights[f] -= step * grad[f];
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
        var model = new LinearModel(dataset.FeatureNames.Length);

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
