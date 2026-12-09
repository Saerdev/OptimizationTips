### Fold the scaler into the weights

Level 2 standardizes every value, stores it, and later multiplies it by a weight. Write out what one feature contributes to a logit:

```
w · (x − mean) / std  =  (w / std) · x  −  w · mean / std
```

The first part is one number per feature (`w / std`) times the raw input. The second part doesn't depend on the customer at all, so all 12 of them can be added into the bias once. Level 3 computes 12 folded weights and one intercept after the statistics, then scores every customer **straight from the float columns**, in one pass that also computes the risk and the flag:

```csharp
scale[j] = table.Weights[j] / std;
intercept -= scale[j] * mean;
...
for (int j = 0; j < features; j++) logit += scale[j] * columns[j][i];
```

This is a standard trick in ML deployment: a `StandardScaler` followed by a linear model is itself a linear model, and exporters fold the scaler into the weights so it costs nothing at inference time.

What it removes, per run at the default size:

| | Level 2 | Level 3 |
|---|---|---|
| Temporary columns allocated | 12 × 280 KB | none |
| Values written, then read back | 420,000 | none |
| Memory the job touches | ~5 MB | 1.7 MB (the input) |
| Arithmetic per value when scoring | subtract, multiply, multiply-add | multiply-add |

### Four running sums instead of one

With the temporary columns gone, the job touches a third of the memory, and a different cost shows up: the 24 loops that compute the means and variances. Each one is a single running total:

```csharp
for (int i = 0; i < rows; i++) sum += column[i];
```

Every addition needs the result of the one before it, so the loop runs at the adder's **latency**, about 4 cycles per value, while the CPU could start an independent addition every cycle. Level 3 keeps four running sums, each taking every fourth value, and adds them up at the end:

```csharp
for (int i = 0; i < end4; i += 4)
{
    s0 += column[i];
    s1 += column[i + 1];
    s2 += column[i + 2];
    s3 += column[i + 3];
}
```

Four independent chains keep four additions in flight. The compiler won't do this for you, because floating-point addition isn't associative: reordering changes the result slightly. (C compilers do it only under `-ffast-math`.) You opt in by writing it.

### Two fixes that only work together

We measured each change on its own, and neither helps: folding alone leaves level 2's time where it was, and four running sums alone make it slightly slower. Level 2 spends much of its time **on memory traffic**: it allocates, writes and re-reads 3.4 MB of temporary columns on every run, and while the statistics loops compete with that, a faster adder chain doesn't help. Folding removes the traffic, and then the addition chains are the bottleneck, so the four running sums pay off. Together: about **0.75 ms**, roughly 1.5× faster than level 2.

That's worth remembering when a fix "does nothing": it may be correct, and waiting behind a different bottleneck.

### Same flags, slightly different sums

Folding and reordering both change the last bits: `(w / std) · x` rounds differently from `w · ((x − mean) · (1/std))`, and four partial sums add the values in a different order. The output still matches exactly, because what we report is a list of flagged customers and an average rounded to four decimals, and those differences are about ten orders of magnitude too small to move either.

That's the general rule when you change the order or shape of floating-point work: **compare results with a tolerance or after rounding, never bit for bit**. NumPy's `np.allclose` and PyTorch's `torch.allclose` exist for this.
