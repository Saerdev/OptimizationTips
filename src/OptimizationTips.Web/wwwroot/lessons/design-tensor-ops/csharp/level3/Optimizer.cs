// AdamW calls one fused kernel per step. No temporaries at all: m, v and p are the only state.
public sealed class AdamW(int size)
{
    public const float LearningRate = 1e-3f;
    public const float Beta1 = 0.9f, Beta2 = 0.999f, Epsilon = 1e-8f, WeightDecay = 0.01f;
    const float OneMinusBeta1 = 1f - Beta1, OneMinusBeta2 = 1f - Beta2;

    readonly Tensor m = Tensor.Zeros(size);
    readonly Tensor v = Tensor.Zeros(size);
    int t;

    // Updates p in place.
    public void Step(Tensor p, Tensor g)
    {
        t++;
        Kernels.AdamWUpdate(p, g, m, v, LearningRate, Beta1, Beta2, OneMinusBeta1, OneMinusBeta2,
            correction1: 1f - MathF.Pow(Beta1, t), correction2: 1f - MathF.Pow(Beta2, t), Epsilon, WeightDecay);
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
