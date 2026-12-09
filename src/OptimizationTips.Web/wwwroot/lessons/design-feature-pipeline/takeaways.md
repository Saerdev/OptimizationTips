## Takeaways

- **"Each step returns a new dataset" is a copy per step.** Five transformers mean five full copies of the data, all alive at once, before the model sees a value. Count the materializations, not just the loops.
- **Stream records through all the stages.** One row through every step, then the next row, needs no intermediate datasets and keeps the working set in cache. Steps that need the whole dataset (fit, sort, group) are the exception; do them up front.
- **Rows of dictionaries are the wrong shape for tables.** Every value pays a string hash and every row carries its own copy of the schema. Columns of numbers, with the schema stored once, are 5× smaller and need no lookups.
- **Resolve names to positions once.** Which column, which output index, which constants: compile them into a plan before the loop, and the loop is array reads, arithmetic and array writes.
- **Fuse element-wise steps.** Impute, clip and scale applied to a value in registers is one read and one write instead of three of each, and the result is bit-for-bit the same.
- **Keep the readable pipeline as the reference.** The compiled plan should be tested against the step-by-step version on real data.

### What this design costs you

The level 1 pipeline is the most *flexible*: any step can be added, removed or reordered; every intermediate dataset can be inspected; steps don't know about each other, so different people can write them. That's exactly why scikit-learn and pandas look the way they do, and for exploring features in a notebook it's the right design. Level 2 keeps the uniform step interface but gives up the intermediate datasets. Level 3 gives up the uniform interface too: the plan knows which steps exist and in which order, and a new kind of step means changing the compiler.

Use the flexible design while the features are still changing, and compile once they're stable and the pipeline sits in a hot path (batch scoring at scale, real-time serving).

### When *not* to bother

For a few thousand rows, a training job that runs once a day, or a notebook, the copying is milliseconds and the clarity is worth more. If you're in Python, use vectorized pandas/NumPy operations or a pipeline compiler (sklearn-onnx, Polars' lazy engine) instead of hand-writing loops. And if the pipeline reads from a database or a file, measure the I/O first: it often dwarfs the transformations.
