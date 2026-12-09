### One pass for the statistics

Level 3 still reads every column twice for its statistics: once for the mean, then again for the squared distances from that mean. The textbook one-pass alternative adds up `x` and `x²` together and uses `variance = E[x²] − E[x]²`. It's fast, and it's a well-known precision trap: when the values are large compared to their spread, `E[x²]` and `E[x]²` are two big, nearly equal numbers, and subtracting them cancels the leading digits. Account balances around 4,000 with a spread of 3,000 lose a few digits; timestamps or prices around a million with a spread of 1 lose almost all of them, in double.

The fix is to **shift** first. Variance doesn't change when you subtract a constant from every value, so subtract one that's close to the mean. Any value from the column will do:

```csharp
double shift = column[0];
...
double d0 = column[i] - shift;
s0 += d0;        // sum of (x - shift)
q0 += d0 * d0;   // sum of (x - shift)²
...
double meanOffset = (s0 + s1 + s2 + s3) / rows;
double mean = shift + meanOffset;
double std = Math.Sqrt((q0 + q1 + q2 + q3) / rows - meanOffset * meanOffset);
```

The shifted values are about as large as the spread, not as the values themselves, so the subtraction at the end has little to cancel. One pass now reads each value once and does both sums with it, keeping the four running sums per total from level 3.

### Four customers per step

Scoring has the same chain problem the statistics had. Each customer's logit is 12 additions in a row, each waiting for the one before. Level 4 scores **four customers per step**, with four separate logits:

```csharp
for (int j = 0; j < features; j++)
{
    float[] column = columns[j];
    double a = scale[j];
    l0 += a * column[i];
    l1 += a * column[i + 1];
    l2 += a * column[i + 2];
    l3 += a * column[i + 3];
}
```

The four chains are independent, so the CPU works on them side by side, and each column reference and folded weight is loaded once and used four times instead of once per customer. Each logit still adds its features in the same order, so it's exactly the value the one-customer loop computes. The last 0–3 customers go through the plain loop.

The result: about **0.5 ms**, about 1.5× faster than level 3, and **170–190×** faster than the `decimal` original, with the same flagged customers and the same average risk.

### What about float?

Every ML library offers `float`, and PyTorch's default type is `float32`. Would it help here? Not in this code. A scalar float add or multiply costs the same as a double one, and this version has no big temporary arrays left for a smaller type to shrink. Float pays off when it **halves the memory traffic** (large arrays streamed through memory, like a model's weights or a GPU's tensors), and with SIMD, where one instruction handles twice as many floats as doubles. SIMD through the System.Numerics vectors is a further step that pays natively, but the browser's WebAssembly runtime that runs these lessons doesn't speed it up, so we leave it out.

When float *is* worth it, it's usually accurate enough per value. A float has about **7 significant digits**: these inputs were float already, a standardized feature is a small number between about −3 and 3, and a logit's float error would be around a millionth, far smaller than the model's own error.

Where float goes wrong is **long sums**. Adding 35,000 values into one float total, the running total soon gets large, and each new value is added with only 7 digits of the *total's* precision: the small ones get rounded off. Sum in double, or in short float blocks whose totals go into a double (the idea behind **pairwise summation**, which NumPy's `np.sum` uses on float arrays).

### When to stay with double or decimal

- **Money.** Neither float nor double can store 0.10 exactly, and the rounding is visible in totals. Keep money in `decimal` or in whole cents (`long`): exactness matters there, and the cost is worth it.
- **Long accumulations:** running totals, counters, sums over millions of rows, simulation state integrated over thousands of steps. Accumulate in double.
- **Subtracting nearly equal numbers**, like an unshifted `E[x²] − E[x]²`: shift first, as above, or use two passes.
- **When the result must be bit-for-bit reproducible**, e.g. for audits. Any change of type or summation order changes the last bits.
