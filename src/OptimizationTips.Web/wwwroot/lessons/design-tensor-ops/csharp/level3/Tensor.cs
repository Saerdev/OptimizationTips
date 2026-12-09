// The tensor is now just a named buffer. The math moved into a kernel: one function that
// does the whole AdamW update for each element, the way a framework's fused optimizer does.
public sealed class Tensor
{
    public float[] Data { get; }
    public int Length => Data.Length;

    Tensor(float[] data) => Data = data;

    public static Tensor Zeros(int length) => new(new float[length]);
    public static Tensor From(float[] values) => new((float[])values.Clone()); // copies
    public static Tensor Wrap(float[] values) => new(values);                   // shares
}

public static class Kernels
{
    // One pass over the parameters: each element of p, m, v and g is read once, and
    // p, m and v are written once. Same formulas, same order of operations as before.
    public static void AdamWUpdate(
        Tensor param, Tensor grad, Tensor mean, Tensor variance,
        float lr, float beta1, float beta2, float oneMinusBeta1, float oneMinusBeta2,
        float correction1, float correction2, float epsilon, float weightDecay)
    {
        var p = param.Data;
        var g = grad.Data;
        var m = mean.Data;
        var v = variance.Data;
        if (g.Length != p.Length || m.Length != p.Length || v.Length != p.Length)
            throw new ArgumentException("All four tensors must have the same shape.");

        for (int i = 0; i < p.Length; i++)
        {
            float gi = g[i];
            float mi = m[i] * beta1 + gi * oneMinusBeta1;
            float vi = v[i] * beta2 + gi * gi * oneMinusBeta2;
            m[i] = mi;
            v[i] = vi;
            float mHat = mi / correction1;
            float vHat = vi / correction2;
            p[i] = p[i] - lr * (mHat / (MathF.Sqrt(vHat) + epsilon) + weightDecay * p[i]);
        }
    }
}
