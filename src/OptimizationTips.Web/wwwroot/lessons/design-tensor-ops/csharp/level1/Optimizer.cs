// AdamW (Adam with decoupled weight decay, the usual optimizer for transformers), written
// exactly like the paper and most tutorials: one line per formula.
public sealed class AdamW(int size)
{
    public const float LearningRate = 1e-3f;
    public const float Beta1 = 0.9f, Beta2 = 0.999f, Epsilon = 1e-8f, WeightDecay = 0.01f;
    const float OneMinusBeta1 = 1f - Beta1, OneMinusBeta2 = 1f - Beta2;

    Tensor m = Tensor.Zeros(size);   // running mean of the gradients
    Tensor v = Tensor.Zeros(size);   // running mean of the squared gradients
    int t;

    // Returns the updated parameters.
    public Tensor Step(Tensor p, Tensor g)
    {
        t++;
        m = Beta1 * m + OneMinusBeta1 * g;
        v = Beta2 * v + OneMinusBeta2 * (g * g);
        var mHat = m / (1f - MathF.Pow(Beta1, t));   // bias correction: m and v start at zero
        var vHat = v / (1f - MathF.Pow(Beta2, t));
        var step = mHat / (Tensor.Sqrt(vHat) + Epsilon) + WeightDecay * p;  // decoupled weight decay
        return p - LearningRate * step;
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
            p = optimizer.Step(p, batches[step % batches.Length]);
        return p.Data;
    }
}
