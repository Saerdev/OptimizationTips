### Evaluate whole columns into bitmasks

Turn the loop inside out. Instead of "for each transaction, walk the tree", do "for each node of the tree, process the whole batch":

1. **Columns.** `Columns.Build` copies each field the rules mention into its own `double[]` (enums and booleans as numbers). Text fields like `Country` are **dictionary-encoded**: each distinct string gets a small number, once per batch, so comparing text becomes comparing numbers.
2. **Masks.** A node's answer is no longer a `bool` but a `ulong[]` with one bit per transaction. A leaf such as `Amount > 600` is one tight loop over the `Amount` column that sets bits. `AllOf` is a bitwise `&` of its children's masks, `AnyOf` is `|`, `Not` is `~`: 64 transactions per instruction.
3. **First match.** The engine keeps a `remaining` mask of transactions no rule has claimed yet. For each rule in order, `mask & remaining` are its hits; they're recorded and removed from `remaining`.

Each comparison operator is a `struct` implementing `ITest`, and `Kernels.Fill<TTest>` is generic over it, so the JIT compiles a separate loop per operator with the test inlined. No delegate call per record at all.

### Shared work, done once

Equality tests on low-cardinality fields are where the rules overlap: 36 limit rules ask `MerchantCategory == X` for 12 different X, and `CustomerTier == Y` for 3 Ys. `Columns.EqualMask` computes the mask for each `(field, value)` pair once per batch and caches it, so those 72 comparisons cost 15 column passes, and every later use is an array copy of 313 words. It's a bitmap index, built on the fly.

### Cost per batch

| | Level 2 | Level 3 |
|---|---|---|
| tree walks | 20,000 (one per transaction) | 1 |
| work per comparison | a delegate call per transaction | a loop over 20,000 numbers, ~1 ns each |
| `Category == X` | asked per rule, per transaction | 15 masks (12 categories, 3 tiers), built once |
| `And` / `Or` | a branch per transaction | one `&` / `|` per 64 transactions |

About **1.6 ms** per batch: **more than 3× faster than level 2** and **50-70× faster than the original** (depending on the run), with the same decision for every transaction.

### The trade-offs

- **No short-circuit per record.** Every comparison runs for every transaction, even ones an earlier condition already ruled out. It's still faster, because a branch-free loop over an array costs about a nanosecond and a delegate call five, but it means a rule with an expensive leaf (a regex, a lookup) would now run that leaf for everyone.
- **Batch-shaped.** This design wants a batch. For one transaction at a time (a synchronous authorisation API) level 2 is the right engine.
- **Less general.** Text fields only support `==` and `!=` (ordering codes isn't ordering strings), and every new operator needs a kernel. The interpreter did all of that with one `Compare` method.

This is how analytical databases and dataframe libraries evaluate a `WHERE` clause: column at a time, into selection bitmaps (DuckDB, ClickHouse, Arrow compute kernels).
