// The same nodes and closures, but the graph is built once and replayed: every node also gets
// a forward closure that recomputes its value from its inputs, and a Graph remembers the
// topological order so nobody sorts it again. (TensorFlow 1 and torch.jit work this way.)
public sealed class Value
{
    public double Data;
    public double Grad;

    internal readonly Value[] Children;
    internal Action Forward = NoOp;
    internal Action Backward = NoOp;
    static readonly Action NoOp = () => { };

    public Value(double data) : this(data, []) { }

    Value(double data, Value[] children)
    {
        Data = data;
        Children = children;
    }

    public static Value operator +(Value a, Value b)
    {
        var result = new Value(a.Data + b.Data, [a, b]);
        result.Forward = () => result.Data = a.Data + b.Data;
        result.Backward = () =>
        {
            a.Grad += result.Grad;
            b.Grad += result.Grad;
        };
        return result;
    }

    public static Value operator -(Value a, Value b)
    {
        var result = new Value(a.Data - b.Data, [a, b]);
        result.Forward = () => result.Data = a.Data - b.Data;
        result.Backward = () =>
        {
            a.Grad += result.Grad;
            b.Grad -= result.Grad;
        };
        return result;
    }

    public static Value operator *(Value a, Value b)
    {
        var result = new Value(a.Data * b.Data, [a, b]);
        result.Forward = () => result.Data = a.Data * b.Data;
        result.Backward = () =>
        {
            a.Grad += b.Data * result.Grad;
            b.Grad += a.Data * result.Grad;
        };
        return result;
    }

    public Value Relu()
    {
        var input = this;
        var result = new Value(Data < 0 ? 0 : Data, [this]);
        result.Forward = () => result.Data = input.Data < 0 ? 0 : input.Data;
        result.Backward = () => input.Grad += (result.Data > 0 ? 1.0 : 0.0) * result.Grad;
        return result;
    }
}

// A graph captured once: the nodes in topological order, sorted a single time.
public sealed class Graph
{
    readonly Value[] order;
    public Value Output { get; }

    public Graph(Value output)
    {
        Output = output;
        var nodes = new List<Value>();
        var visited = new HashSet<Value>();
        void Visit(Value node)
        {
            if (!visited.Add(node)) return;
            foreach (var child in node.Children) Visit(child);
            nodes.Add(node);
        }
        Visit(output);
        order = [.. nodes];
    }

    // Recompute every value from the current leaves (inputs and parameters).
    public void Forward()
    {
        foreach (var node in order) node.Forward();
    }

    public void Backward()
    {
        foreach (var node in order) node.Grad = 0;
        Output.Grad = 1;
        for (int i = order.Length - 1; i >= 0; i--)
            order[i].Backward();
    }
}
