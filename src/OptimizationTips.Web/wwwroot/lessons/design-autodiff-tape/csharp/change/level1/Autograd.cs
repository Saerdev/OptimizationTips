// A scalar autograd engine in the style of micrograd (and of PyTorch's autograd, one number
// at a time). Every operation creates a node that remembers its inputs and a closure that
// knows how to push the gradient back to them. Backward() sorts the graph and runs them.
public sealed class Value
{
    public double Data;
    public double Grad;

    readonly Value[] children;
    Action backward = NoOp;
    static readonly Action NoOp = () => { };

    public Value(double data) : this(data, []) { }

    Value(double data, Value[] children)
    {
        Data = data;
        this.children = children;
    }

    public static Value operator +(Value a, Value b)
    {
        var result = new Value(a.Data + b.Data, [a, b]);
        result.backward = () =>
        {
            a.Grad += result.Grad;
            b.Grad += result.Grad;
        };
        return result;
    }

    public static Value operator -(Value a, Value b)
    {
        var result = new Value(a.Data - b.Data, [a, b]);
        result.backward = () =>
        {
            a.Grad += result.Grad;
            b.Grad -= result.Grad;
        };
        return result;
    }

    public static Value operator *(Value a, Value b)
    {
        var result = new Value(a.Data * b.Data, [a, b]);
        result.backward = () =>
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
        result.backward = () => input.Grad += (result.Data > 0 ? 1.0 : 0.0) * result.Grad;
        return result;
    }

    // CHANGE: a new node type. tanh(x), with derivative 1 - tanh(x)².
    public Value Tanh()
    {
        var input = this;
        var result = new Value(Math.Tanh(Data), [this]);
        result.backward = () => input.Grad += (1 - result.Data * result.Data) * result.Grad;
        return result;
    }

    // Reverse-mode autodiff: order the graph so every node comes after its inputs
    // (a depth-first topological sort), then run the backward closures from the output down.
    public void Backward()
    {
        var order = new List<Value>();
        var visited = new HashSet<Value>();
        void Visit(Value node)
        {
            if (!visited.Add(node)) return;
            foreach (var child in node.children) Visit(child);
            order.Add(node);
        }
        Visit(this);

        Grad = 1;
        for (int i = order.Count - 1; i >= 0; i--)
            order[i].backward();
    }
}
