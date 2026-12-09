// The same linear model, with the training step written as a kernel: it walks the batch's
// raw buffers with pointers and handles four samples per pass over the weights.
public sealed class LinearModel(int features)
{
    readonly float[] weights = new float[features];
    readonly float[] grad = new float[features];
    float bias;

    public unsafe double TrainStep(Batch batch)
    {
        int rows = batch.Count, n = weights.Length;
        float b = bias, gradBias = 0;
        double loss = 0;

        fixed (float* w = weights, g = grad, data = batch.Dataset.Features, y = batch.Dataset.Labels)
        fixed (int* index = batch.Indices)
        {
            for (int f = 0; f < n; f++) g[f] = 0;

            int s = 0;
            for (; s + 4 <= rows; s += 4)
            {
                float* x0 = data + (long)index[s] * n;
                float* x1 = data + (long)index[s + 1] * n;
                float* x2 = data + (long)index[s + 2] * n;
                float* x3 = data + (long)index[s + 3] * n;

                // Four predictions in one pass: each weight is loaded once and used four times.
                // Each sum still adds its features in order 0..n-1, as in level 1.
                float p0 = b, p1 = b, p2 = b, p3 = b;
                for (int f = 0; f < n; f++)
                {
                    float wf = w[f];
                    p0 += wf * x0[f];
                    p1 += wf * x1[f];
                    p2 += wf * x2[f];
                    p3 += wf * x3[f];
                }
                float e0 = p0 - y[index[s]], e1 = p1 - y[index[s + 1]];
                float e2 = p2 - y[index[s + 2]], e3 = p3 - y[index[s + 3]];
                loss += (double)e0 * e0;
                loss += (double)e1 * e1;
                loss += (double)e2 * e2;
                loss += (double)e3 * e3;

                // Four gradient updates in one pass: each g[f] is loaded and stored once, and
                // still receives the samples' contributions in batch order.
                for (int f = 0; f < n; f++)
                {
                    float gf = g[f];
                    gf += e0 * x0[f];
                    gf += e1 * x1[f];
                    gf += e2 * x2[f];
                    gf += e3 * x3[f];
                    g[f] = gf;
                }
                gradBias += e0;
                gradBias += e1;
                gradBias += e2;
                gradBias += e3;
            }

            // The last 0-3 samples, one at a time.
            for (; s < rows; s++)
            {
                float* x = data + (long)index[s] * n;
                float p = b;
                for (int f = 0; f < n; f++) p += w[f] * x[f];
                float e = p - y[index[s]];
                loss += (double)e * e;
                for (int f = 0; f < n; f++) g[f] += e * x[f];
                gradBias += e;
            }

            float step = Harness.LearningRate / rows;
            for (int f = 0; f < n; f++) w[f] -= step * g[f];
        }
        bias = b - Harness.LearningRate / rows * gradBias;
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
