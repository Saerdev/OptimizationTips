### Hot fields in columns, every position read once

**The structure change:** the rows become **columns**. `PositionTable` has one array per field (`Book[]`, `Instrument[]`, `Quantity[]`, `AverageCost[]`, …) and `InstrumentTable` the same. Row `p` of the portfolio is "index `p` in every array". This is *struct of arrays* (SoA), the layout databases call columnar.

```text
level 2 (array of structs):  [Book Instr Qty AvgCost Pnl Fees Opened ...][Book Instr Qty ...][...]
level 3 (struct of arrays):  Book[]     [b b b b b b b b ...]
                             Instrument [i i i i i i i i ...]
                             Quantity[] [q q q q q q q q ...]
                             AverageCost[] ...  (never touched by the stress test)
```

The stress test reads only the three hot position columns and three hot instrument columns. Each 64-byte cache line it fetches now holds 16 quantities, or 16 book indexes, all of which it uses. The cold columns are still there for the code that needs them (the P&L screen, the trade blotter), but they no longer travel through the cache with every revaluation.

The second change follows from the first: once a position's hot fields are a few numbers, **read them once and apply all 12 scenarios**. The shock factors are rearranged into rows (`sectorFactor[sector * 12 + k]`), the results into `pnl[book * 12 + k]`, and the inner loop runs over scenarios:

```csharp
double value = quantity[p] * lastPrice[i] * usdRates[c];
for (int k = 0; k < s; k++)
    pnlRow[k] += value * sectorRow[k] * currencyRow[k] - value;
```

Every (book, scenario) total still adds the same positions in the same order, so the results are identical.

| At 200,000 positions, 12 scenarios | Level 2 | Level 3 |
|---|---|---|
| Bytes read per position per run | 12 × 112 | 16, once |
| Position data streamed per run | ≈ 270 MB | ≈ 3 MB |
| Time per run (native) | ≈ 5.5 ms | ≈ 1.5 ms |

About **3.5×** over level 2, and well over **100×** against the original.

### Which half did what

Measured separately on the machine these numbers come from: the columns alone (still one pass per scenario) give about 1.2×, the single pass alone (on the level 2 structs) about 3.4×. That machine has an unusually large CPU cache (96 MB), which holds most of level 2's rows anyway. On a typical laptop with 8–16 MB of cache, level 2 has to stream its 112-byte rows from main memory 12 times, and the columns are worth much more. The general rule: the less of your working set fits in cache, the more layout matters. Measure on the hardware you ship to.

### What it costs

A position is no longer an object you can pass around; it's an index that only means something together with its table. Adding a field means adding an array, sizing it, and copying it in `Reordered`. Sorting moves eight arrays in lockstep, and forgetting one corrupts the data silently. The scenario loop is now tied to a specific layout of `pnl` and the factor tables. That's the trade: the data is shaped for this one loop, and every other piece of code has to work with that shape.
