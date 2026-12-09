// Layers in the style of Keras or torch.nn: each one takes an input vector and returns a new
// output vector, so layers compose in any order and each can be tested on its own. Inputs are
// IReadOnlyList<float>, so a caller can pass an array, a List<float> or a slice of a bigger
// array (an ArraySegment) without copying it.
public interface ILayer
{
    float[] Forward(IReadOnlyList<float> input);
}

public sealed class Dense(DenseWeights weights) : ILayer
{
    readonly int inputs = weights.In, outputs = weights.Out;
    readonly float[] w = weights.Weights, bias = weights.Bias;

    public float[] Forward(IReadOnlyList<float> input)
    {
        if (input.Count != inputs)
            throw new ArgumentException($"Dense layer expects {inputs} inputs, got {input.Count}.");

        var output = new float[outputs];
        for (int o = 0; o < outputs; o++)
        {
            // Dot product of weight row o with the input.
            int row = o * inputs;
            float sum = 0;
            for (int i = 0; i < inputs; i++)
                sum = MathF.FusedMultiplyAdd(w[row + i], input[i], sum);   // sum + w·x, rounded once
            output[o] = sum + bias[o];
        }
        return output;
    }
}

public sealed class Relu : ILayer
{
    public float[] Forward(IReadOnlyList<float> input)
    {
        var output = new float[input.Count];
        for (int i = 0; i < output.Length; i++)
            output[i] = input[i] > 0 ? input[i] : 0;
        return output;
    }
}
