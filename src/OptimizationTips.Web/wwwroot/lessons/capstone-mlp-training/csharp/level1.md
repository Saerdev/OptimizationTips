### A tour of the starting code

The solution file is a tiny deep-learning framework plus the script that uses it, top to bottom:

**`Tensor`** is a 2-D array of doubles (`Rows`, `Cols`, a flat `Data` array) with an indexer `t[row, col]`. It has `MatMul`, `Transpose`, `Map` (apply a function to every element), `Sum` and `Max`, and the operators `+`, `-` and `*`, which work element by element and broadcast a one-row right-hand side over every row, like NumPy. Every operation returns a **new** tensor; none of them change their inputs.

**`Node`** is the autodiff engine. A node holds a `Value` tensor, a `Grad` tensor of the same shape, the nodes it was computed from, and a `PropagateGrad` closure that knows how to pass its gradient back to them. The static methods `MatMul`, `Add`, `Relu` and `SoftmaxCrossEntropy` compute a value and create the node with the right closure. For example, a matrix product C = A · B passes back `C.Grad · Bᵀ` to A and `Aᵀ · C.Grad` to B. `Backward()` sorts the graph so every node comes after its inputs (a depth-first search), sets the loss's gradient to 1, and runs the closures from the loss backwards.

**Layers.** `Layer` is the abstract base: `Forward(Node)` and `Parameters()`. `Linear` holds a weight node (inputs × outputs) and a bias node, and computes `input · W + b`. `ReLU` has no parameters. `Sequential` runs a list of layers in order and gathers their parameters.

**Data.** `Dataset` returns a `Sample` for an index: the features as a one-row tensor and the label as a one-hot tensor. `DataLoader` shuffles the indices with a Fisher-Yates shuffle every epoch and hands out lists of 32 samples.

**`Sgd`** moves every parameter by `−learning rate / batch size × gradient` and resets the gradients to zero.

**`Trainer.Train`** is the training loop. For each epoch and each batch it runs every sample through the model, computes the loss, calls `Backward()` (which adds this sample's gradient into every parameter's `Grad`), and after the batch lets the optimizer take a step. It records the average loss of each epoch and finally counts how many test samples the model classifies correctly.

### What the harness gives you

`TrainingJob` holds the training and test data as `double[][]` rows with `int` labels, the starting weights of the three layers, and the hyperparameters: 8 epochs, batches of 32, learning rate 0.05, and the seed for the shuffle. `Describe` prints the first and last epoch's loss to six decimals and the test accuracy, so a change that alters any arithmetic shows up immediately.

Press **Run** to see the timing. The starting code takes around 0.25 s natively at the default size.
