### Stream each row through every step

The structure change is the transformer contract. Instead of `Dataset Transform(Dataset data)`, a step is now `void Apply(Row row)`: it changes **one row, in place**. The `Pipeline` turns the loops inside out:

```csharp
for (int r = 0; r < table.RowCount; r++)
{
    row.Load(table, r);
    foreach (var step in steps) step.Apply(row);
    row.WriteTo(columns, values, r * columns.Length);
}
```

Instead of every row through one step, then every row through the next, it's one row through every step, then the next row. There are no intermediate datasets at all. And since nothing keeps a row after it's written to the output, there's only **one** `Row` object: `Load` clears its dictionaries and refills them from the table.

The transformers' bodies barely changed: the same lookups, the same formulas, minus the `Clone()` and the list. That's typical: the big win in this step comes from the *contract*, not from rewriting the math.

### What it buys

| Per row | Level 1 | Level 2 |
|---|---|---|
| `Row` objects | 6 | 0 (one, reused) |
| Dictionaries allocated | 12 | 0 |
| Entries copied by `Clone()` | ≈ 55 | 0 |
| Hash operations | ≈ 90 | ≈ 90 |

The entire run now allocates the output matrix and nothing else, so the garbage collector has nothing to do, and the one row being worked on stays in the L1 cache while all five steps run on it. That's the essence of a **single-pass pipeline**, and the reason streaming engines (and Spark's whole-stage code generation, and LINQ's lazy `Select` chains) process one record through all stages before moving to the next.

### What it costs

You lose the intermediate datasets. "Show me the data after clipping" now means adding a step that copies rows out, on purpose. Steps that need the *whole* dataset (fitting a scaler, sorting, de-duplicating) can't be `Apply(Row)` steps; that's why the fitting happens beforehand, and why streaming systems distinguish between per-record stages and stages that need a barrier. And in-place mutation means a step that keeps a reference to the row would see it change under it.

### What's left

The row is still a pair of dictionaries keyed by strings, so each value still costs a hash of its column name on every read and write: about 90 per row. The steps are still separate objects that each look up their own columns, and the final `WriteTo` looks up all 23 columns once more, by name, to put them in the order the model wants.
