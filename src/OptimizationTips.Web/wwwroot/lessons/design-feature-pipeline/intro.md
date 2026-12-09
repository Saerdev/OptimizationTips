## The ticket

> **ML-302:** The churn model's batch scoring went from 25,000 customers to all of them, and feature preparation now takes longer than scoring itself. The data team wants the same features in the real-time path, too, where we have 20 ms per request.

Before the churn model sees a customer, the raw data goes through a feature pipeline built like scikit-learn's: a list of fitted **transformers**, each with a `Transform` method.

1. **Impute**: missing numbers (`NaN`) become the column's mean.
2. **Clip**: outliers are clamped to the 1st–99th percentile range (a few incomes were typed with extra zeros).
3. **Scale**: every number becomes `(x - mean) / std`.
4. **One-hot**: `plan`, `region` and `device` become one 0/1 column per known category; unknown categories (`"legacy"`) get all zeros.
5. **Interactions**: three products of scaled features, such as `age*income`.

The statistics (means, percentiles, categories) were computed when the pipeline was fitted; this lesson is about applying it. Each transformer takes a `Dataset` (a list of rows, each row a dictionary from column name to value) and returns a new one, never touching its input. That's the design scikit-learn and pandas teach: steps that compose, can be reordered, tested one by one and inspected in between.

The arithmetic is tiny: a comparison, a clamp, a subtraction and a division per number, a few multiplications per row. What isn't tiny is everything around it: five full copies of the dataset, two dictionaries per row per copy, and a hash lookup by column name for every value touched.

### What you'll learn

- What "each step returns a new dataset" costs: copies, allocations and memory that stay alive across the pipeline
- Streaming: pushing one row through all the steps instead of every row through one step
- Why a dictionary per row is the wrong shape for tabular data, and what a columnar layout gives you
- Compiling a pipeline: resolving names, positions and constants once, then running one fused loop
- What you give up: inspectable intermediate results, freely reorderable steps, and a uniform step interface
