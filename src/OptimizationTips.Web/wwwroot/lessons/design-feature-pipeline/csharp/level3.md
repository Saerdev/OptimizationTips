### Compile the pipeline into a plan

Every name lookup in level 2 asks a question whose answer never changes: where does `"income"` live, which output column is `"plan=pro"`, which two columns make `"age*income"`? The structure change is to answer all of them **once**, before the loop, and keep only the answers.

`FeaturePlan.Compile` (in `Dataset.cs`) turns the fitted pipeline and the model's column order into three small arrays:

- a `NumericStep` per numeric column: its source column, its output position, and the constants of all three numeric transformers (impute value, clip range, mean and standard deviation)
- a `OneHotStep` per categorical column: a dictionary from category to output position
- an `InteractionStep` per product: its output position and the positions of its two factors

There are no rows anymore. `FeaturePipeline.Execute` reads the raw table's columns directly and writes the output matrix directly, in one loop over the rows:

```csharp
double v = table.Numeric[step.Source][r];
if (double.IsNaN(v)) v = step.Impute;
v = Math.Clamp(v, step.Low, step.High);
row[step.Output] = (v - step.Mean) / step.Std;
```

Impute, clip and scale are **fused**: one read, three operations in registers, one write. One-hot needs no zeros written at all (a new `double[]` is already zero), just one `1.0` per categorical column, found with one dictionary lookup per row. Interactions read two values the loop has just written.

### Same answer, bit for bit

Each value goes through exactly the same operations in the same order as in level 1 (`IsNaN`, `Math.Clamp`, subtract, divide; the products of the scaled values), so the output matrix is identical. Fusing element-wise steps never changes the arithmetic, only where the intermediate values are kept.

### The numbers

| Per row | Level 1 | Level 2 | Level 3 |
|---|---|---|---|
| Objects allocated | 18 (rows and dictionaries) | 0 | 0 |
| Hash operations | ≈ 90 | ≈ 90 | **3** |
| Values copied between steps | ≈ 55 | 0 | 0 |
| Memory per row of output | ≈ 1 KB dictionary | ≈ 1 KB (reused) | **184 bytes** |

This is what compiled feature pipelines do: sklearn-onnx and Spark's code generation turn a pipeline of transformers into one function over columns, and feature stores precompile transformation graphs for exactly the real-time path in the ticket.

### What it costs

The plan bakes in the step order. It fuses impute → clip → scale because that's the pipeline we have; put the scaler before the clipper and `Compile` would have to change (or you'd generate the loop from the step list, which is what real pipeline compilers do). Adding a new kind of transformer means teaching the compiler about it, not just writing a class with a `Transform` method. Intermediate results don't exist, so debugging means comparing outputs against the level 1 pipeline, which is worth keeping around as the readable reference for tests.
