// A minimal NumPy-style tensor: a flat buffer of floats. Every operator returns a new
// tensor and never changes its inputs, so expressions read like the math on paper.
// All element-wise operators share two helpers, Map and Zip, so adding an operator
// (or a new activation function) is one line.
public sealed class Tensor
{
    public float[] Data { get; }
    public int Length => Data.Length;

    Tensor(float[] data) => Data = data;

    public static Tensor Zeros(int length) => new(new float[length]);
    public static Tensor From(float[] values) => new((float[])values.Clone()); // copies
    public static Tensor Wrap(float[] values) => new(values);                   // shares

    // A new tensor with f applied to every element.
    public Tensor Map(Func<float, float> f) => new(Data.Select(f).ToArray());

    // A new tensor with f applied to each pair of elements. Shapes must match.
    public Tensor Zip(Tensor other, Func<float, float, float> f)
    {
        if (Length != other.Length)
            throw new ArgumentException($"Shapes don't match: {Length} and {other.Length}.");
        return new(Data.Zip(other.Data, f).ToArray());
    }

    public static Tensor operator +(Tensor a, Tensor b) => a.Zip(b, (x, y) => x + y);
    public static Tensor operator -(Tensor a, Tensor b) => a.Zip(b, (x, y) => x - y);
    public static Tensor operator *(Tensor a, Tensor b) => a.Zip(b, (x, y) => x * y);
    public static Tensor operator /(Tensor a, Tensor b) => a.Zip(b, (x, y) => x / y);

    // Scalar broadcast: the scalar is combined with every element.
    public static Tensor operator *(float s, Tensor a) => a.Map(x => s * x);
    public static Tensor operator /(Tensor a, float s) => a.Map(x => x / s);
    public static Tensor operator +(Tensor a, float s) => a.Map(x => x + s);

    public static Tensor Sqrt(Tensor a) => a.Map(MathF.Sqrt);
}
