// A sequential model: the output of each layer is the input of the next.
public sealed class Sequential(IReadOnlyList<ILayer> layers)
{
    public float[] Forward(IReadOnlyList<float> sample)
    {
        var x = sample;
        foreach (var layer in layers)
            x = layer.Forward(x);
        return (float[])x;
    }

    // Dense, ReLU, Dense, ReLU, ..., Dense.
    public static Sequential From(DenseWeights[] dense)
    {
        var layers = new List<ILayer>();
        for (int l = 0; l < dense.Length; l++)
        {
            layers.Add(new Dense(dense[l]));
            if (l < dense.Length - 1) layers.Add(new Relu());
        }
        return new Sequential(layers);
    }
}

public static class Inference
{
    // Scores every sample, one at a time, the way a request handler would.
    public static float[] Predict(Input input)
    {
        var model = Sequential.From(input.Dense);
        var scores = new float[input.Count * Harness.Classes];
        for (int s = 0; s < input.Count; s++)
        {
            // The sample is a view into the big feature array: no copy.
            var sample = new ArraySegment<float>(input.Features, s * Harness.FeatureCount, Harness.FeatureCount);
            var output = model.Forward(sample);
            output.CopyTo(scores, s * Harness.Classes);
        }
        return scores;
    }
}
