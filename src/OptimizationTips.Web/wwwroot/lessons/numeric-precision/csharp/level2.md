### double and plain loops

Same three steps, same order of operations, but in `double` and with `for` loops:

- The mean and variance are two plain loops over the float column, adding up in a `double`.
- Standardizing writes each value straight into a `double[]`, with no intermediate `decimal[]` copy.
- Scoring is one loop over customers with a small inner loop over the 12 features, and `Math.Exp` works on the double directly.

That's about **1.1–1.2 ms**, roughly **75–85× faster** than level 1, and it produces exactly the same list of flagged customers and the same average risk. Most of that factor is the number type: one hardware instruction instead of a method call per operation. The rest is not paying a delegate call per value and not allocating a 16-byte copy of every number.

### Multiply by the reciprocal instead of dividing

One more line changed:

```csharp
double invStd = 1 / std;
for (int i = 0; i < rows; i++) z[i] = (column[i] - mean) * invStd;
```

Division is the slowest of the basic operations even in hardware: a double division takes over ten cycles, and the CPU can't start a new one every cycle the way it can with multiplications. Dividing 420,000 values by the same 12 numbers is wasted work: compute `1 / std` once per column and multiply. In this job, dividing instead makes level 2 about 2× slower.

The results can differ from true division in the last bit of a double, which is about a millionth of a millionth of the value. For standardized features that's irrelevant; compilers don't make this change for you precisely because it isn't *bit-for-bit* identical.

### Is double accurate enough?

A double has about 16 significant digits. Adding up 35,000 values loses a few of them to rounding along the way, leaving more than ten: far beyond what 7-digit float inputs and 2-digit weights can justify. NumPy uses double (`float64`) by default for exactly this reason: it's the "don't think about it" choice for numerical work, and it's fast.

### Can float be even faster?

`float` is half the size of `double`, so it's tempting to just swap the type. We tried it: level 2's loops in `float` run in **the same time** as in `double`. A scalar float add or multiply takes the same time as a double one, and the 12 temporary columns (3.4 MB in double, 1.7 MB in float) are written once and read once either way.

Those temporary columns are the real clue. Level 2 writes 420,000 standardized values to memory only to read each of them back once, to multiply it by a weight. Level 3 stops building them at all.
