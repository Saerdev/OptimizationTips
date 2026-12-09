// A flat tape: every operation is one row in a set of parallel arrays (an op code, the indices
// of its two inputs, its value and its gradient). A "value" is just its row number. Forward
// and backward are two loops over the rows, with a switch on the op code.
public enum Op : byte { Leaf, Add, Sub, Mul, Relu, Tanh }   // CHANGE: a new op code

public sealed class Tape
{
    Op[] ops = new Op[1024];
    int[] left = new int[1024];
    int[] right = new int[1024];
    public double[] Data = new double[1024];
    public double[] Grad = new double[1024];
    public int Count { get; private set; }

    public int Leaf(double value) => Record(Op.Leaf, -1, -1, value);
    public int Add(int a, int b) => Record(Op.Add, a, b, Data[a] + Data[b]);
    public int Sub(int a, int b) => Record(Op.Sub, a, b, Data[a] - Data[b]);
    public int Mul(int a, int b) => Record(Op.Mul, a, b, Data[a] * Data[b]);
    public int Relu(int a) => Record(Op.Relu, a, -1, Data[a] < 0 ? 0 : Data[a]);
    public int Tanh(int a) => Record(Op.Tanh, a, -1, Math.Tanh(Data[a]));   // CHANGE

    int Record(Op op, int a, int b, double value)
    {
        if (Count == ops.Length)
        {
            int size = Count * 2;
            Array.Resize(ref ops, size);
            Array.Resize(ref left, size);
            Array.Resize(ref right, size);
            Array.Resize(ref Data, size);
            Array.Resize(ref Grad, size);
        }
        ops[Count] = op;
        left[Count] = a;
        right[Count] = b;
        Data[Count] = value;
        return Count++;
    }

    // Rows were recorded in creation order, so every row comes after its inputs:
    // the tape is already topologically sorted.
    public void Forward()
    {
        var data = Data;
        for (int i = 0; i < Count; i++)
        {
            int a = left[i], b = right[i];
            switch (ops[i])
            {
                case Op.Add: data[i] = data[a] + data[b]; break;
                case Op.Sub: data[i] = data[a] - data[b]; break;
                case Op.Mul: data[i] = data[a] * data[b]; break;
                case Op.Relu: data[i] = data[a] < 0 ? 0 : data[a]; break;
                case Op.Tanh: data[i] = Math.Tanh(data[a]); break;   // CHANGE
            }
        }
    }

    public void Backward(int output)
    {
        var data = Data;
        var grad = Grad;
        Array.Clear(grad, 0, Count);
        grad[output] = 1;
        for (int i = Count - 1; i >= 0; i--)
        {
            int a = left[i], b = right[i];
            double g = grad[i];
            switch (ops[i])
            {
                case Op.Add:
                    grad[a] += g;
                    grad[b] += g;
                    break;
                case Op.Sub:
                    grad[a] += g;
                    grad[b] -= g;
                    break;
                case Op.Mul:
                    grad[a] += data[b] * g;
                    grad[b] += data[a] * g;
                    break;
                case Op.Relu:
                    grad[a] += (data[i] > 0 ? 1.0 : 0.0) * g;
                    break;
                case Op.Tanh:   // CHANGE: d tanh(x)/dx = 1 - tanh(x)²
                    grad[a] += (1 - data[i] * data[i]) * g;
                    break;
            }
        }
    }
}
