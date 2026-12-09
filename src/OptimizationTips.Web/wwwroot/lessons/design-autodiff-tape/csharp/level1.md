### The original: a graph of Value objects

`Autograd.cs` is the engine. Each operator creates a `Value` holding the result, an array of its inputs (`children`), and a closure (`backward`) that applies the chain rule for that operation: for `a * b`, `a.Grad += b.Data * result.Grad` and `b.Grad += a.Data * result.Grad`. `Backward()` does a depth-first topological sort of the graph, with a `HashSet` to remember which nodes it has visited, so that every node runs after everything that depends on it. Then it calls the closures from the loss down.

`Training.cs` is the model: `Neuron`, `Layer` and `Mlp`, each a few lines, and `Trainer.Run`, which for every step zeroes the gradients, runs the batch through the model (building the graph), calls `Backward()` and moves every weight against its gradient.

It is the textbook design for good reasons: the model is plain code, any control flow works (an `if` in `Forward` just builds a different graph), and each operation's derivative sits right next to it.

### What one step builds

Per sample, the model performs:

| Part | Operations |
|---|---|
| Hidden layer 1: 16 neurons × 2 inputs | 32 `*`, 32 `+`, 16 ReLU |
| Hidden layer 2: 16 neurons × 16 inputs | 256 `*`, 256 `+`, 16 ReLU |
| Output: 16 inputs | 16 `*`, 16 `+` |
| Error and square | 1 `-`, 1 `*` |

That's 642 nodes per sample, **about 20,600 per step** for a batch of 32, plus 434 leaves (inputs, targets, the 337 weights). Each operation node allocates four objects: the `Value` (48 bytes), its `children` array (32–40 bytes), the closure's captured variables (40 bytes) and the `Action` delegate (64 bytes). That's around **190 bytes and 4 allocations per multiply**, roughly **4 MB per step**, all of it garbage one step later.

Then `Backward()` builds a `List` and a `HashSet` of 21,000 entries, growing both several times, and visits every node through a recursive call. Only after that do the closures run, each one an indirect call that does one or two multiply-adds.

### Where the time goes

At the default size (25 steps) the run builds and sorts more than half a million nodes. Per node, the useful arithmetic is one multiply and one add in each direction: a couple of nanoseconds. Allocating the node, hashing it into the visited set, recursing into it and calling its closure costs around a hundred times that, plus the garbage collections the 100 MB of short-lived objects trigger.

And note that **every step builds the same graph**. The batch changes, the weights change, but the shape of the computation (which operation feeds which) is identical from step 1 to step 25.

PyTorch pays the same kind of per-operation overhead in eager mode, which is why it's fast only when each operation is a big tensor operation: the overhead is per node, the work is per element. With scalars, the overhead is everything.

> **Spot it in code review:** an object, an array and a lambda created per arithmetic operation, inside a loop that runs thousands of times. And a graph that's rebuilt and re-sorted every iteration even though its shape never changes.

Press **Run** to see the timing, then move on to level 2.
