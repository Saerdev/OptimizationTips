### CSR: three flat arrays for the whole batch

**Compressed sparse row** (CSR) stores a sparse matrix, one row per document, in three plain arrays:

```
offsets  [0, 172, 301, 470, ...]        document d's entries are offsets[d] .. offsets[d + 1]
indices  [17, 4023, 9, 311, ...]        the term id of each non-zero
values   [2, 1, 5, 1, ...]              its count
```

Every document's non-zeros sit next to each other, and all documents sit one after the other: no per-document objects, no hash tables, no pointers. It's the format of SciPy's `csr_matrix` (what scikit-learn's vectorizers return), of `torch.sparse_csr_tensor`, and of most sparse libraries in other languages.

### Building it without hashing

To count each ticket's words we use one scratch `int[50_000]` of counts, allocated once for the whole batch:

```csharp
foreach (int word in corpus.Documents[d])
    if (counts[word]++ == 0) indices[nonZeros++] = word;   // first time we see this word
```

The first time a word shows up, its id is appended to `indices`. Afterwards we copy the counts into `values` and **reset only the slots this ticket touched**, so the scratch array is all zeros again for the next ticket without ever clearing 50,000 slots. Each word is now one array increment instead of a hash lookup. (This "dense scratch plus a list of touched slots" trick is how sparse libraries build matrices too.)

Scoring is the same loop as level 2, over a slice of two arrays instead of a dictionary:

```csharp
for (int k = offsets[d]; k < offsets[d + 1]; k++)
{
    int term = indices[k];
    float count = values[k];
    for (int c = 0; c < classes; c++) scores[c] += count * corpus.Weights[c][term];
}
```

About **1.7 ms**, 3× faster than the dictionary and about **100× faster** than the dense original, with the same predictions and the same scores.

### Sorted or not?

CSR libraries usually keep each row's `indices` **sorted**. That matters when you combine two sparse vectors (a sparse dot product or sum walks both in order, like a merge) or look an entry up by binary search. For a dot product with a dense weight table it doesn't: each non-zero is looked up directly. We measured it: sorting each ticket's term ids with `Array.Sort` took about twice as long as everything else in this level put together. So we leave them in order of first appearance; SciPy tracks this with its `has_sorted_indices` flag.

### Other formats and tricks

- **COO** (coordinate list: row, column, value triples) is easiest to build; **CSC** is CSR by columns, good for column slicing; most libraries convert between them.
- With more documents per batch, storing the weights **term by term** (the 8 queue weights of one word next to each other) turns the 8 scattered reads per word into one cache line. At 1,000 tickets the one-off transpose of the 400,000 weights costs about as much as it saves, so this level doesn't.
- Sparse only pays when the data is sparse. As a rule of thumb, once more than about 10% of the values are non-zero, a dense array with SIMD is usually faster.
