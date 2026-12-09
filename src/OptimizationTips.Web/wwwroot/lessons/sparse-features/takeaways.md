## Takeaways

- **Count the zeros.** If a vector is sized by a vocabulary, a category list or a user base, and filled from a short list, almost all of it is zero. Every loop over it does mostly nothing, expensively.
- **Skipping zeros changes the complexity.** Dense work is O(V) per document, sparse work O(non-zeros). The dense version gets slower when the vocabulary grows; the sparse one doesn't care.
- **A dictionary is the simple sparse vector.** Good for building and updating entry by entry; every access still pays for hashing and the allocations behind it.
- **CSR is the fast one for batches.** Offsets, indices and values in three contiguous arrays: no per-row objects, no hashing, and a forward walk the CPU likes. It's what SciPy, scikit-learn and PyTorch use.
- **Build with a dense scratch array and a list of touched slots.** One array increment per item, and reset only what you touched.
- **Sort only if something needs it.** Sorted indices help merging and searching, not a lookup into a dense table, and sorting can cost more than the rest of the work.

### When *not* to bother

If the data is fairly dense (more than roughly a tenth non-zero), or the dimension is small (a few hundred features), dense arrays are simpler and, with SIMD, usually faster. If you're in Python, keep the `scipy.sparse` matrix that the vectorizer gives you and don't call `.toarray()`. And for text models you'd usually reach for a library (ML.NET's text featurizer, ONNX Runtime) that already handles sparse input.
