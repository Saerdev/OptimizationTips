### The original: a dense vector per document

For every ticket the code allocates a `float[50_000]`, counts its words into it, and then computes 8 dot products of 50,000 elements each: one per queue. It's exactly the picture from the lecture slides, where a document is a point in a 50,000-dimensional space.

Letters for the whole lesson: **d** documents, a vocabulary of **V** = 50,000 words, **c** = 8 classes, and **t** ≈ 170 distinct words per ticket (about 220 words in total).

### Count the work

| Per ticket | Dense (level 1) | Needed |
|---|---|---|
| Feature slots | 50,000 (200 KB) | ~170 non-zero |
| Multiply-adds | 8 × 50,000 = 400,000 | 8 × 170 ≈ 1,350 |
| Bytes read from the weights | 8 × 200 KB = 1.6 MB | ~5 KB |

Only **0.34%** of the feature slots are non-zero. The other 99.66% hold `0`, and `0 × weight` adds nothing to the score, but the loop multiplies them all anyway. At the default 1,000 tickets that's **400 million** multiply-adds, of which 1.3 million matter. It takes about **165 ms**.

The cost is O(d · V · c): it grows with the size of the **vocabulary**, not with the length of the tickets. That's why the ticket says it got slow when the vocabulary grew, even though the tickets didn't change at all.

### The allocation, too

A `float[50_000]` is 200 KB. Anything over 85 KB goes on the .NET **large object heap**, which is only cleaned up by the most expensive kind of garbage collection, and every new array has to be zeroed before use. One thousand tickets means 200 MB of arrays allocated, zeroed, and thrown away.

### Sparse data is everywhere in ML

Bag-of-words and TF-IDF text features, one-hot encoded categories (a "country" column becomes 200 columns, one of them 1), user × item ratings, graph adjacency matrices: all mostly zeros. That's why scikit-learn's `CountVectorizer` returns a **sparse matrix**, not a NumPy array, and why calling `.toarray()` on one is a classic way to run out of memory.

> **Spot it in code review:** a feature vector sized by a vocabulary, a category count or a number of users, filled from a short list of items. If most entries stay zero, the loops over it are mostly multiplying by zero.

Press **Run** to see the timing, then move on to level 2.
