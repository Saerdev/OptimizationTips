## The ticket

> **ML-231:** The pricing team wants to retrain the demand-curve model on every pricing run instead of once a night. Training a tiny MLP takes seconds and the profiler is all allocations and `HashSet.Add`. Is our autograd engine the problem?

A few years ago someone on the team wrote a small automatic differentiation engine, closely following Andrej Karpathy's *micrograd*. It's a lovely piece of code. A `Value` wraps one number. Every `+`, `-`, `*` and `Relu()` returns a new `Value` that remembers its inputs and a closure that knows how to pass the gradient back to them. You write the model as ordinary code, call `loss.Backward()`, and every weight has its gradient. That is exactly how PyTorch's autograd works, one scalar at a time instead of one tensor at a time.

The model is a small multi-layer perceptron (2 inputs, two hidden layers of 16 ReLU neurons, 1 output) trained with mini-batch gradient descent on 32 samples per step. Each step runs the model on the batch, which builds a graph of about **21,000 nodes**, and then walks it backwards.

As a teaching tool and for a one-off fit it was perfect. Running it inside every pricing job means paying for the graph machinery on every step, and the graph machinery turns out to be almost all of the cost: the actual math is a few multiplications per node.

### What you'll learn

- What reverse-mode autodiff does: record the operations, then apply the chain rule backwards in topological order
- What a graph of node objects and closures costs per operation, and why it's rebuilt every step
- Static graphs: build once, replay many times (TensorFlow 1, `torch.jit`, CUDA graphs)
- Tapes: operations as rows of op codes and indices in flat arrays, forward and backward as two loops (the design of JAX's jaxprs, Stan and most C++ AD libraries)
- What each design asks of you when you add a new operation
