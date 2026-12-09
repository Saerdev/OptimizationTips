// AdamW with in-place updates: m, v and p are updated where they live, and the temporaries
// are two scratch tensors allocated once, in the constructor.
public sealed class AdamW(int size)
{
    public const float LearningRate = 1e-3f;
    public const float Beta1 = 0.9f, Beta2 = 0.999f, Epsilon = 1e-8f, WeightDecay = 0.01f;
    const float OneMinusBeta1 = 1f - Beta1, OneMinusBeta2 = 1f - Beta2;

    readonly Tensor m = Tensor.Zeros(size);
    readonly Tensor v = Tensor.Zeros(size);
    readonly Tensor update = Tensor.Zeros(size);   // scratch: mHat, then the step
    readonly Tensor denominator = Tensor.Zeros(size); // scratch: vHat, then sqrt(vHat) + eps
    int t;

    // Updates p in place.
    public void Step(Tensor p, Tensor g)
    {
        t++;
        Tensor.Multiply(m, Beta1, into: m);
        Tensor.AddScaled(m, g, OneMinusBeta1, into: m);              // m = b1*m + (1-b1)*g
        Tensor.Multiply(v, Beta2, into: v);
        Tensor.AddSquareScaled(v, g, OneMinusBeta2, into: v);        // v = b2*v + (1-b2)*g²

        Tensor.Divide(m, 1f - MathF.Pow(Beta1, t), into: update);    // mHat
        Tensor.Divide(v, 1f - MathF.Pow(Beta2, t), into: denominator); // vHat
        Tensor.Sqrt(denominator, into: denominator);
        Tensor.Add(denominator, Epsilon, into: denominator);         // sqrt(vHat) + eps
        Tensor.Divide(update, denominator, into: update);            // mHat / (sqrt(vHat) + eps)
        Tensor.AddScaled(update, p, WeightDecay, into: update);      // + weightDecay * p
        Tensor.Multiply(update, LearningRate, into: update);         // lr * (...)
        Tensor.Subtract(p, update, into: p);
    }
}

public static class Training
{
    public static float[] Run(float[] initialParameters, float[][] gradients, int steps)
    {
        var p = Tensor.From(initialParameters);
        var batches = Array.ConvertAll(gradients, Tensor.Wrap);
        var optimizer = new AdamW(p.Length);
        for (int step = 0; step < steps; step++)
            optimizer.Step(p, batches[step % batches.Length]);
        return p.Data;
    }
}
