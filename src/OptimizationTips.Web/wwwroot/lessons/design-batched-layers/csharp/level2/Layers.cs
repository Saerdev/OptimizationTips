// Layers now work on a whole batch: a matrix with one row per sample. Each layer owns its
// output matrix, allocated once for the largest batch, and returns it from every call.
public sealed class Matrix(int capacityRows, int cols)
{
    public readonly float[] Data = new float[capacityRows * cols];   // row-major
    public readonly int Cols = cols;
    public int Rows;
}

public interface ILayer
{
    // The returned matrix belongs to the layer and is overwritten by its next call.
    Matrix Forward(Matrix input);
}

public sealed class Dense(DenseWeights weights, int maxBatch) : ILayer
{
    readonly int inputs = weights.In, outputs = weights.Out;
    readonly float[] w = weights.Weights, bias = weights.Bias;
    readonly Matrix output = new(maxBatch, weights.Out);

    public Matrix Forward(Matrix input)
    {
        if (input.Cols != inputs)
            throw new ArgumentException($"Dense layer expects {inputs} inputs, got {input.Cols}.");

        int rows = input.Rows;
        output.Rows = rows;
        var x = input.Data;
        var y = output.Data;

        for (int o = 0; o < outputs; o++)
        {
            // Weight row o is loaded once per four samples and stays in the L1 cache for the
            // whole batch. Four independent sums keep the CPU's adders busy.
            var row = w.AsSpan(o * inputs, inputs);
            float b = bias[o];
            int s = 0;
            for (; s + 4 <= rows; s += 4)
            {
                var x0 = x.AsSpan(s * inputs, inputs);
                var x1 = x.AsSpan((s + 1) * inputs, inputs);
                var x2 = x.AsSpan((s + 2) * inputs, inputs);
                var x3 = x.AsSpan((s + 3) * inputs, inputs);
                float sum0 = 0, sum1 = 0, sum2 = 0, sum3 = 0;
                for (int i = 0; i < row.Length; i++)
                {
                    float wi = row[i];
                    sum0 = MathF.FusedMultiplyAdd(wi, x0[i], sum0);
                    sum1 = MathF.FusedMultiplyAdd(wi, x1[i], sum1);
                    sum2 = MathF.FusedMultiplyAdd(wi, x2[i], sum2);
                    sum3 = MathF.FusedMultiplyAdd(wi, x3[i], sum3);
                }
                y[s * outputs + o] = sum0 + b;
                y[(s + 1) * outputs + o] = sum1 + b;
                y[(s + 2) * outputs + o] = sum2 + b;
                y[(s + 3) * outputs + o] = sum3 + b;
            }
            for (; s < rows; s++)   // the last 1–3 samples of a batch
            {
                var xs = x.AsSpan(s * inputs, inputs);
                float sum = 0;
                for (int i = 0; i < row.Length; i++)
                    sum = MathF.FusedMultiplyAdd(row[i], xs[i], sum);
                y[s * outputs + o] = sum + b;
            }
        }
        return output;
    }
}

public sealed class Relu(int width, int maxBatch) : ILayer
{
    readonly Matrix output = new(maxBatch, width);

    public Matrix Forward(Matrix input)
    {
        output.Rows = input.Rows;
        var x = input.Data;
        var y = output.Data;
        int n = input.Rows * input.Cols;
        for (int i = 0; i < n; i++)
            y[i] = x[i] > 0 ? x[i] : 0;
        return output;
    }
}
