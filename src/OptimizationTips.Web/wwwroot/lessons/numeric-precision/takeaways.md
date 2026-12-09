## Takeaways

- **`decimal` is software math.** It's exact for decimal quantities like money, and about a hundred times slower than `double` in a loop. Don't pick it for statistics, ML or geometry "for accuracy": it can't add digits the inputs never had. `double` (one instruction per operation, about 16 digits) is the safe default for numerical work.
- **Divide once, multiply many times.** A division costs several multiplications. When you divide many values by the same number, compute its reciprocal once.
- **Fold fixed preprocessing into the model.** A scaler followed by a linear model is one linear model: fold the means and standard deviations into the weights and the bias, and skip the temporary columns entirely.
- **One pass for mean and variance, but shift first.** `E[x²] − E[x]²` on raw values cancels digits; subtracting any value close to the mean first keeps the one-pass formula accurate.
- **A single running total is a chain of waits.** Each addition waits for the one before. Several independent totals (or several customers per step) keep the CPU's adders busy; the compiler won't reorder floating-point math for you. But a fix like this only shows once memory traffic is out of the way.
- **`float` is only faster when it changes how much fits.** Scalar float math runs at the same speed as double; float pays when it halves the bytes streamed through memory, or with SIMD. Per value it's accurate enough for features, weights and scores; long sums belong in double.
- **Changing the type or the order of additions changes the last bits.** Compare such results with a tolerance or after rounding (`np.allclose`), not for exact equality.

### When *not* to bother

If the table has a few thousand rows, any version is instant: write level 2, the plain double loops, and stop. Levels 3 and 4's four-at-a-time loops make the code longer for a gain that only shows on big tables, and SIMD (System.Numerics vectors) is a further step that pays natively but not in this browser runtime. Most real scoring jobs should call a library rather than hand-tune loops (NumPy, scikit-learn, ONNX Runtime, ML.NET), which already standardize and score with vectorized float or double. And when the numbers are money, keep `decimal` (or integer cents): being exact is the requirement there, and you should pay for it.
