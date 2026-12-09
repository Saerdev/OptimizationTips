// The same model, recorded onto a tape. Neurons hold row numbers instead of Value objects;
// the mini-batch is recorded once and every step replays the tape's two loops.
public sealed class Neuron
{
    public readonly int[] Weights;
    public readonly int Bias;
    readonly bool relu;

    public Neuron(Tape tape, ReadOnlySpan<double> weightsThenBias, bool relu)
    {
        Weights = new int[weightsThenBias.Length - 1];
        for (int i = 0; i < Weights.Length; i++) Weights[i] = tape.Leaf(weightsThenBias[i]);
        Bias = tape.Leaf(weightsThenBias[^1]);
        this.relu = relu;
    }

    public int Forward(Tape tape, int[] x)
    {
        int activation = Bias;
        for (int i = 0; i < Weights.Length; i++)
            activation = tape.Add(activation, tape.Mul(Weights[i], x[i]));
        return relu ? tape.Relu(activation) : activation;
    }

    public IEnumerable<int> Parameters() => [.. Weights, Bias];
}

public sealed class Layer(Neuron[] neurons)
{
    public int[] Forward(Tape tape, int[] x) => Array.ConvertAll(neurons, n => n.Forward(tape, x));
    public IEnumerable<int> Parameters() => neurons.SelectMany(n => n.Parameters());
}

public sealed class Mlp
{
    readonly Layer[] layers;

    // sizes = [inputs, hidden..., outputs]; hidden layers use ReLU, the output goes through tanh.
    public Mlp(Tape tape, int[] sizes, double[] initialWeights)
    {
        layers = new Layer[sizes.Length - 1];
        int offset = 0;
        for (int l = 0; l < layers.Length; l++)
        {
            int fanIn = sizes[l];
            var neurons = new Neuron[sizes[l + 1]];
            for (int n = 0; n < neurons.Length; n++)
            {
                neurons[n] = new Neuron(tape, initialWeights.AsSpan(offset, fanIn + 1), relu: l < layers.Length - 1);
                offset += fanIn + 1;
            }
            layers[l] = new Layer(neurons);
        }
    }

    public int Forward(Tape tape, int[] x)
    {
        foreach (var layer in layers) x = layer.Forward(tape, x);
        return tape.Tanh(x[0]);   // CHANGE: squash the output into [-1, 1]
    }

    public int[] Parameters() => [.. layers.SelectMany(l => l.Parameters())];
}

public static class Trainer
{
    public static Report Run(Input input)
    {
        var tape = new Tape();
        var model = new Mlp(tape, Harness.LayerSizes, input.InitialWeights);
        var parameters = model.Parameters();
        var losses = new double[input.Steps];
        int batch = Harness.BatchSize;

        // Record the mini-batch once, with placeholder leaves for the inputs and targets.
        var inputs = new int[batch * 2];
        var targets = new int[batch];
        int total = -1;
        for (int k = 0; k < batch; k++)
        {
            inputs[2 * k] = tape.Leaf(0);
            inputs[2 * k + 1] = tape.Leaf(0);
            targets[k] = tape.Leaf(0);
            int error = tape.Sub(model.Forward(tape, [inputs[2 * k], inputs[2 * k + 1]]), targets[k]);
            int squared = tape.Mul(error, error);
            total = total < 0 ? squared : tape.Add(total, squared);
        }
        int loss = tape.Mul(total, tape.Leaf(1.0 / batch));

        var data = tape.Data;
        var grad = tape.Grad;
        for (int step = 0; step < input.Steps; step++)
        {
            for (int k = 0; k < batch; k++)
            {
                int s = (step * batch + k) % input.Samples;
                data[inputs[2 * k]] = input.Features[2 * s];
                data[inputs[2 * k + 1]] = input.Features[2 * s + 1];
                data[targets[k]] = input.Targets[s];
            }

            tape.Forward();
            tape.Backward(loss);
            foreach (int p in parameters) data[p] -= Harness.LearningRate * grad[p];
            losses[step] = data[loss];
        }

        return new Report(losses, [.. parameters.Select(p => data[p])]);
    }
}
