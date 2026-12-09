// The same tensor, with NumPy's `out=` style: every operation writes into a tensor the
// caller passes in (which may be one of the inputs). Nothing here allocates.
public sealed class Tensor
{
    public float[] Data { get; }
    public int Length => Data.Length;

    Tensor(float[] data) => Data = data;

    public static Tensor Zeros(int length) => new(new float[length]);
    public static Tensor From(float[] values) => new((float[])values.Clone()); // copies
    public static Tensor Wrap(float[] values) => new(values);                   // shares

    // into = a * s
    public static Tensor Multiply(Tensor a, float s, Tensor into)
    {
        var (x, r) = Unary(a, into);
        for (int i = 0; i < r.Length; i++) r[i] = x[i] * s;
        return into;
    }

    // into = a / s
    public static Tensor Divide(Tensor a, float s, Tensor into)
    {
        var (x, r) = Unary(a, into);
        for (int i = 0; i < r.Length; i++) r[i] = x[i] / s;
        return into;
    }

    // into = a + s
    public static Tensor Add(Tensor a, float s, Tensor into)
    {
        var (x, r) = Unary(a, into);
        for (int i = 0; i < r.Length; i++) r[i] = x[i] + s;
        return into;
    }

    // into = sqrt(a)
    public static Tensor Sqrt(Tensor a, Tensor into)
    {
        var (x, r) = Unary(a, into);
        for (int i = 0; i < r.Length; i++) r[i] = MathF.Sqrt(x[i]);
        return into;
    }

    // into = a + b * s   (PyTorch's add(a, b, alpha=s))
    public static Tensor AddScaled(Tensor a, Tensor b, float s, Tensor into)
    {
        var (x, y, r) = Binary(a, b, into);
        for (int i = 0; i < r.Length; i++) r[i] = x[i] + y[i] * s;
        return into;
    }

    // into = a + (b * b) * s   (PyTorch's addcmul(a, b, b, value=s))
    public static Tensor AddSquareScaled(Tensor a, Tensor b, float s, Tensor into)
    {
        var (x, y, r) = Binary(a, b, into);
        for (int i = 0; i < r.Length; i++) r[i] = x[i] + y[i] * y[i] * s;
        return into;
    }

    // into = a - b
    public static Tensor Subtract(Tensor a, Tensor b, Tensor into)
    {
        var (x, y, r) = Binary(a, b, into);
        for (int i = 0; i < r.Length; i++) r[i] = x[i] - y[i];
        return into;
    }

    // into = a / b
    public static Tensor Divide(Tensor a, Tensor b, Tensor into)
    {
        var (x, y, r) = Binary(a, b, into);
        for (int i = 0; i < r.Length; i++) r[i] = x[i] / y[i];
        return into;
    }

    static (float[] X, float[] Result) Unary(Tensor a, Tensor into)
    {
        if (a.Length != into.Length)
            throw new ArgumentException($"Shapes don't match: {a.Length} and {into.Length}.");
        return (a.Data, into.Data);
    }

    static (float[] X, float[] Y, float[] Result) Binary(Tensor a, Tensor b, Tensor into)
    {
        if (a.Length != b.Length || a.Length != into.Length)
            throw new ArgumentException($"Shapes don't match: {a.Length}, {b.Length} and {into.Length}.");
        return (a.Data, b.Data, into.Data);
    }
}
