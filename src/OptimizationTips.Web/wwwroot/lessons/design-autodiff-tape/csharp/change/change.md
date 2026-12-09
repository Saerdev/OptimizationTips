## Change request

> **ML-240:** We're reusing the model for a yes/no question: is a price point inside the profitable band? Targets are now +1 (inside) or -1 (outside). Please squash the model's output through **tanh** so predictions land in [-1, 1].

The new harness generates the new labels; everything else (the data layout, the weights, the training loop, the entry point) is the same. Your job is to give the engine a `tanh` operation and use it on the output of `Mlp.Forward`.

The math is the same in both designs:

- forward: `t = Math.Tanh(x)`
- backward: `x.grad += (1 - t * t) * t.grad` (use the output value `t`, not `x`, so both designs compute the same thing)

Until you add it, your code still compiles and trains, but it fits a linear output to ±1 labels and the result won't match the reference.

### In the graph of Value objects (level 1)

One new method on `Value`, next to `Relu()`:

```csharp
public Value Tanh()
{
    var input = this;
    var result = new Value(Math.Tanh(Data), [this]);
    result.backward = () => input.Grad += (1 - result.Data * result.Data) * result.Grad;
    return result;
}
```

and in `Mlp.Forward`, `return x[0].Tanh();`. That's it. Nothing else in the engine knows or cares: `Backward()` sorts whatever graph it's given and calls whatever closures it finds. The forward math and the derivative sit together, so a reviewer can check them in one glance.

### In the tape (level 3)

The same math has to go into **four** places, and they must agree:

1. a new member in the `Op` enum: `Tanh`
2. a recording method: `public int Tanh(int a) => Record(Op.Tanh, a, -1, Math.Tanh(Data[a]));`
3. a case in `Forward()`: `case Op.Tanh: data[i] = Math.Tanh(data[a]); break;`
4. a case in `Backward()`: `case Op.Tanh: grad[a] += (1 - data[i] * data[i]) * g; break;`

then `return tape.Tanh(x[0]);` in `Mlp.Forward`. Forget step 3 and the forward replay silently keeps the value from the recording; forget step 4 and the gradient silently stops at the tanh and the model never learns. Neither is a compile error.

### What to notice

- **Level 1 is open for extension.** An operation is a self-contained object that brings its own behaviour. That's why PyTorch lets you write a custom `autograd.Function` with a `forward` and a `backward` in one class.
- **The tape is closed.** An operation is data, interpreted by loops that must know every op code. Adding one means touching the enum and both interpreters, which is exactly why compilers and AD libraries have a fixed set of *primitives* and build everything else out of them (`tanh` could also be written with `exp`, `+` and `/`, at the cost of more rows).
- **The speed gap survives the change.** The tape version is still dozens of times faster: the new op is one more `case` in a jump table, while in level 1 it's one more node type with its own closure allocation per use.
