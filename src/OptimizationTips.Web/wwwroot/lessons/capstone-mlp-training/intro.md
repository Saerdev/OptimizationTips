## The ticket

> **EDGE-55:** The fault classifier is retrained on each factory gateway every night from that day's sensor data. The gateways have no Python, so we wrote a small C# training toolkit. Training on 384 samples for 8 epochs takes a quarter of a second on a dev laptop, and several seconds on the gateways' little ARM boards. We'd like to retrain every few minutes instead.

The team needed to train a small neural network where only .NET runs, so they built what they knew from PyTorch: a `Tensor` class with NumPy-style operators, **automatic differentiation** with a graph of `Node`s that each know how to pass gradients back, `Linear` and `ReLU` layers in a `Sequential` model, a `Dataset` and `DataLoader` that shuffle and batch the samples, and an `Sgd` optimizer. The training script on top is ten lines and reads exactly like a PyTorch tutorial.

The model is a multi-layer perceptron: 16 sensor readings in, two hidden layers of 64 units with ReLU, 4 fault classes out, trained with softmax cross-entropy and mini-batch SGD (batches of 32). It works: the loss goes down every epoch and the model gets most test samples right. It's just slow, and every piece of the toolkit contributes.

### Your goal

Make `Trainer.Train` at least **25× faster** at the default size (384 samples, 8 epochs) while producing **exactly the same result**: the same loss in every epoch to six decimals, and the same test accuracy. That means the same network, the same starting weights, the same shuffle, the same batches and the same update rule. Floating-point addition isn't associative, so "the same result" also means adding up every sum in the same order as the starting code; the harness comments spell out the training procedure.

This is a whole small system, not one loop. Some of the cost is in how single operations are implemented, some in how many objects every training step creates, and some in the *design*: what the toolkit's abstractions force every step to do. You can change anything in the solution file, including replacing the toolkit, as long as `Trainer.Train(TrainingJob)` still returns a `TrainingReport`.

### What you can use

- [A textbook matrix multiply walks down the columns](lessons/matrix-multiply-order): loop order and keeping results in registers
- [Scoring every customer in decimal, for accuracy](lessons/numeric-precision): choosing number types, and what they cost
- [Every tensor operator allocates a new tensor](lessons/design-tensor-ops): fused, in-place kernels and reused buffers
- [Every training step builds a graph of node objects](lessons/design-autodiff-tape): tapes instead of graphs, and writing out the backward pass
- [Every layer runs once per sample](lessons/design-batched-layers): batched computation
- [Every batch is copied together from dictionaries](lessons/design-data-loader): views instead of copies
- [Splitting a payments CSV into millions of strings](lessons/csv-import): what allocation and the garbage collector cost
