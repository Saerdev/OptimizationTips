// The model is unchanged. What changed is the training loop: the graph for one mini-batch is
// built once, with placeholder leaves for the inputs and targets, and every step only fills
// in the placeholders and replays it.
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

    // sizes = [inputs, hidden..., outputs]; hidden layers use ReLU, the output layer is linear.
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
        return x[0];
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

        // Build the mini-batch graph once. The leaves are placeholders we refill every step.
        var inputs = new Value[batch][];
        var targets = new Value[batch];
        Value total = null;
        for (int k = 0; k < batch; k++)
        {
            inputs[k] = [new Value(0), new Value(0)];
            targets[k] = new Value(0);
            var error = model.Forward(inputs[k]) - targets[k];
            var squared = error * error;
            total = total is null ? squared : total + squared;
        }
        var graph = new Graph(total * new Value(1.0 / batch));

        for (int step = 0; step < input.Steps; step++)
        {
            for (int k = 0; k < batch; k++)
            {
                int s = (step * batch + k) % input.Samples;
                inputs[k][0].Data = input.Features[2 * s];
                inputs[k][1].Data = input.Features[2 * s + 1];
                targets[k].Data = input.Targets[s];
            }

            graph.Forward();
            graph.Backward();
            foreach (var p in parameters) p.Data -= Harness.LearningRate * p.Grad;
            losses[step] = graph.Output.Data;
        }

        return new Report(losses, [.. parameters.Select(p => p.Data)]);
    }
}
