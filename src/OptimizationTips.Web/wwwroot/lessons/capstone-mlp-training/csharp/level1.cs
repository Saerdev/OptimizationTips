// A small deep-learning toolkit in the style of PyTorch, and the training script that uses it.
//   Tensor      a 2-D array of doubles with NumPy-style operators
//   Node        a value in the computation graph that knows how to pass gradients back (autodiff)
//   Layer       Linear and ReLU layers, put together by Sequential
//   DataLoader  shuffles the dataset and hands out batches of samples
//   Sgd         the optimizer
//   Trainer     the training loop

// ======================================================================== Tensor

public sealed class Tensor
{
    public int Rows { get; }
    public int Cols { get; }
    public double[] Data { get; }

    public Tensor(int rows, int cols)
    {
        Rows = rows;
        Cols = cols;
        Data = new double[rows * cols];
    }

    public static Tensor Zeros(int rows, int cols) => new(rows, cols);

    public static Tensor Scalar(double value)
    {
        var t = new Tensor(1, 1);
        t.Data[0] = value;
        return t;
    }

    public static Tensor Row(double[] values)
    {
        var t = new Tensor(1, values.Length);
        Array.Copy(values, t.Data, values.Length);
        return t;
    }

    public static Tensor FromRows(double[][] rows)
    {
        var t = new Tensor(rows.Length, rows[0].Length);
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < t.Cols; c++) t[r, c] = rows[r][c];
        return t;
    }

    public double this[int row, int col]
    {
        get => Data[row * Cols + col];
        set => Data[row * Cols + col] = value;
    }

    public Tensor MatMul(Tensor other)
    {
        if (Cols != other.Rows) throw new ArgumentException($"Can't multiply {Rows}x{Cols} by {other.Rows}x{other.Cols}");
        var result = new Tensor(Rows, other.Cols);
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < other.Cols; j++)
            {
                double sum = 0;
                for (int k = 0; k < Cols; k++) sum += this[i, k] * other[k, j];
                result[i, j] = sum;
            }
        }
        return result;
    }

    public Tensor Transpose()
    {
        var result = new Tensor(Cols, Rows);
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Cols; c++) result[c, r] = this[r, c];
        return result;
    }

    public Tensor Map(Func<double, double> f)
    {
        var result = new Tensor(Rows, Cols);
        for (int i = 0; i < Data.Length; i++) result.Data[i] = f(Data[i]);
        return result;
    }

    public double Sum()
    {
        double sum = 0;
        foreach (double v in Data) sum += v;
        return sum;
    }

    public double Max()
    {
        double max = double.NegativeInfinity;
        foreach (double v in Data) if (v > max) max = v;
        return max;
    }

    // Element-wise operators. A one-row right-hand side is broadcast over every row, like NumPy.
    public static Tensor operator +(Tensor a, Tensor b) => Zip(a, b, (x, y) => x + y);
    public static Tensor operator -(Tensor a, Tensor b) => Zip(a, b, (x, y) => x - y);
    public static Tensor operator *(Tensor a, Tensor b) => Zip(a, b, (x, y) => x * y);
    public static Tensor operator *(Tensor a, double s) => a.Map(x => x * s);

    static Tensor Zip(Tensor a, Tensor b, Func<double, double, double> f)
    {
        if (a.Cols != b.Cols || (b.Rows != a.Rows && b.Rows != 1))
            throw new ArgumentException($"Shapes {a.Rows}x{a.Cols} and {b.Rows}x{b.Cols} don't match");
        var result = new Tensor(a.Rows, a.Cols);
        for (int r = 0; r < a.Rows; r++)
            for (int c = 0; c < a.Cols; c++)
                result[r, c] = f(a[r, c], b[b.Rows == 1 ? 0 : r, c]);
        return result;
    }
}

// ======================================================================== Autodiff

// A node in the computation graph: its value, the gradient of the loss with respect to it,
// the nodes it was computed from, and how to pass its gradient back to them.
public sealed class Node
{
    public Tensor Value;
    public Tensor Grad;
    public readonly Node[] Inputs;
    public Action PropagateGrad = () => { };

    public Node(Tensor value, params Node[] inputs)
    {
        Value = value;
        Grad = Tensor.Zeros(value.Rows, value.Cols);
        Inputs = inputs;
    }

    public static Node MatMul(Node a, Node b)
    {
        var result = new Node(a.Value.MatMul(b.Value), a, b);
        result.PropagateGrad = () =>
        {
            a.Grad = a.Grad + result.Grad.MatMul(b.Value.Transpose());
            b.Grad = b.Grad + a.Value.Transpose().MatMul(result.Grad);
        };
        return result;
    }

    public static Node Add(Node a, Node b)
    {
        var result = new Node(a.Value + b.Value, a, b);
        result.PropagateGrad = () =>
        {
            a.Grad = a.Grad + result.Grad;
            b.Grad = b.Grad + result.Grad;
        };
        return result;
    }

    public static Node Relu(Node a)
    {
        var result = new Node(a.Value.Map(x => x > 0 ? x : 0), a);
        result.PropagateGrad = () => a.Grad = a.Grad + result.Grad * a.Value.Map(x => x > 0 ? 1 : 0);
        return result;
    }

    // Softmax over the logits, then the cross-entropy with a one-hot target, as one node.
    public static Node SoftmaxCrossEntropy(Node logits, Tensor target)
    {
        double max = logits.Value.Max(); // subtracting the max keeps Math.Exp from overflowing
        Tensor exp = logits.Value.Map(x => Math.Exp(x - max));
        double total = exp.Sum();
        Tensor probabilities = exp.Map(x => x / total);
        double loss = -Math.Log((probabilities * target).Sum());

        var result = new Node(Tensor.Scalar(loss), logits);
        result.PropagateGrad = () => logits.Grad = logits.Grad + (probabilities - target) * result.Grad[0, 0];
        return result;
    }

    // Backpropagation: order the graph so every node comes after its inputs, then pass the
    // gradients back from the loss, in reverse order.
    public void Backward()
    {
        var order = new List<Node>();
        var visited = new HashSet<Node>();
        void Visit(Node node)
        {
            if (!visited.Add(node)) return;
            foreach (var input in node.Inputs) Visit(input);
            order.Add(node);
        }
        Visit(this);

        Grad = Tensor.Scalar(1);
        for (int i = order.Count - 1; i >= 0; i--) order[i].PropagateGrad();
    }
}

// ======================================================================== Layers

public abstract class Layer
{
    public abstract Node Forward(Node input);
    public virtual IEnumerable<Node> Parameters() => [];
}

public sealed class Linear : Layer
{
    public Node Weights { get; }
    public Node Bias { get; }

    public Linear(DenseInit init)
    {
        Weights = new Node(Tensor.FromRows(init.Weights));
        Bias = new Node(Tensor.Row(init.Bias));
    }

    public override Node Forward(Node input) => Node.Add(Node.MatMul(input, Weights), Bias);
    public override IEnumerable<Node> Parameters() => [Weights, Bias];
}

public sealed class ReLU : Layer
{
    public override Node Forward(Node input) => Node.Relu(input);
}

public sealed class Sequential(List<Layer> layers)
{
    public Node Forward(Node input)
    {
        var x = input;
        foreach (var layer in layers) x = layer.Forward(x);
        return x;
    }

    public IEnumerable<Node> Parameters() => layers.SelectMany(l => l.Parameters());
}

// ======================================================================== Data

public sealed record Sample(Tensor Features, Tensor Target);

public sealed class Dataset(double[][] features, int[] labels, int classes)
{
    public int Count => features.Length;

    public Sample this[int index]
    {
        get
        {
            var target = new double[classes];
            target[labels[index]] = 1;
            return new Sample(Tensor.Row(features[index]), Tensor.Row(target));
        }
    }
}

public sealed class DataLoader(Dataset dataset, int batchSize, Random random)
{
    // A fresh random order every epoch (Fisher-Yates), cut into batches.
    public IEnumerable<List<Sample>> Batches()
    {
        int[] order = Enumerable.Range(0, dataset.Count).ToArray();
        for (int i = order.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        for (int start = 0; start < order.Length; start += batchSize)
            yield return order.Skip(start).Take(batchSize).Select(i => dataset[i]).ToList();
    }
}

// ======================================================================== Optimizer

public sealed class Sgd(IEnumerable<Node> parameters, double learningRate)
{
    // The gradients hold the sum over the batch; divide by the batch size to step by the average.
    public void Step(int batchCount)
    {
        double scale = learningRate / batchCount;
        foreach (var p in parameters) p.Value = p.Value - p.Grad * scale;
    }

    public void ZeroGrad()
    {
        foreach (var p in parameters) p.Grad = Tensor.Zeros(p.Value.Rows, p.Value.Cols);
    }
}

// ======================================================================== Training

public static class Trainer
{
    public static TrainingReport Train(TrainingJob job)
    {
        var model = new Sequential(
        [
            new Linear(job.Layers[0]), new ReLU(),
            new Linear(job.Layers[1]), new ReLU(),
            new Linear(job.Layers[2]),
        ]);
        var optimizer = new Sgd(model.Parameters(), job.LearningRate);
        var training = new Dataset(job.TrainFeatures, job.TrainLabels, job.Classes);
        var loader = new DataLoader(training, job.BatchSize, new Random(job.ShuffleSeed));

        var epochLosses = new double[job.Epochs];
        for (int epoch = 0; epoch < job.Epochs; epoch++)
        {
            double lossSum = 0;
            foreach (var batch in loader.Batches())
            {
                foreach (var sample in batch)
                {
                    var loss = Node.SoftmaxCrossEntropy(model.Forward(new Node(sample.Features)), sample.Target);
                    lossSum += loss.Value[0, 0];
                    loss.Backward();
                }
                optimizer.Step(batch.Count);
                optimizer.ZeroGrad();
            }
            epochLosses[epoch] = lossSum / training.Count;
        }

        var test = new Dataset(job.TestFeatures, job.TestLabels, job.Classes);
        int correct = 0;
        for (int i = 0; i < test.Count; i++)
        {
            var sample = test[i];
            Tensor logits = model.Forward(new Node(sample.Features)).Value;
            int predicted = 0;
            for (int c = 1; c < logits.Cols; c++)
                if (logits[0, c] > logits[0, predicted]) predicted = c;
            if (sample.Target[0, predicted] == 1) correct++;
        }
        return new TrainingReport(epochLosses, correct, test.Count);
    }
}
