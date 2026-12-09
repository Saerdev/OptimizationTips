// A multi-layer perceptron built from Values, and plain mini-batch gradient descent.
// Every step builds a fresh graph by running the model, exactly like PyTorch's eager mode.
public sealed class Neuron
{
    public readonly Value[] Weights;
    public readonly Value Bias;
    readonly bool relu;

    public Neuron(ReadOnlySpan<double> weightsThenBias, bool relu)
    {
        Weights = new Value[weightsThenBias.Length - 1];
        for (int i = 0; i < Weights.Length; i++) Weights[i] = new Value(weightsThenBias[i]);
        Bias = new Value(weightsThenBias[^1]);
        this.relu = relu;
    }

    public Value Forward(Value[] x)
    {
        Value activation = Bias;
        for (int i = 0; i < Weights.Length; i++)
            activation = activation + Weights[i] * x[i];
        return relu ? activation.Relu() : activation;
    }

    public IEnumerable<Value> Parameters() => [.. Weights, Bias];
}

public sealed class Layer(Neuron[] neurons)
{
    public Value[] Forward(Value[] x) => Array.ConvertAll(neurons, n => n.Forward(x));
    public IEnumerable<Value> Parameters() => neurons.SelectMany(n => n.Parameters());
}

public sealed class Mlp
{
    readonly Layer[] layers;

    // sizes = [inputs, hidden..., outputs]; hidden layers use ReLU, the output goes through tanh.
    public Mlp(int[] sizes, double[] initialWeights)
    {
        layers = new Layer[sizes.Length - 1];
        int offset = 0;
        for (int l = 0; l < layers.Length; l++)
        {
            int fanIn = sizes[l];
            var neurons = new Neuron[sizes[l + 1]];
            for (int n = 0; n < neurons.Length; n++)
            {
                neurons[n] = new Neuron(initialWeights.AsSpan(offset, fanIn + 1), relu: l < layers.Length - 1);
                offset += fanIn + 1;
            }
            layers[l] = new Layer(neurons);
        }
    }

    public Value Forward(Value[] x)
    {
        foreach (var layer in layers) x = layer.Forward(x);
        return x[0].Tanh();   // CHANGE: squash the output into [-1, 1]
    }

    public List<Value> Parameters() => [.. layers.SelectMany(l => l.Parameters())];
}

public static class Trainer
{
    public static Report Run(Input input)
    {
        var model = new Mlp(Harness.LayerSizes, input.InitialWeights);
        var parameters = model.Parameters();
        var losses = new double[input.Steps];
        int batch = Harness.BatchSize;

        for (int step = 0; step < input.Steps; step++)
        {
            foreach (var p in parameters) p.Grad = 0;

            // Mean squared error over the mini-batch.
            Value total = null;
            for (int k = 0; k < batch; k++)
            {
                int s = (step * batch + k) % input.Samples;
                Value[] x = [new Value(input.Features[2 * s]), new Value(input.Features[2 * s + 1])];
                var error = model.Forward(x) - new Value(input.Targets[s]);
                var squared = error * error;
                total = total is null ? squared : total + squared;
            }
            var loss = total * new Value(1.0 / batch);

            loss.Backward();
            foreach (var p in parameters) p.Data -= Harness.LearningRate * p.Grad;
            losses[step] = loss.Data;
        }

        return new Report(losses, [.. parameters.Select(p => p.Data)]);
    }
}
