### A clustered index, pruned with the triangle inequality

Products of the same category have similar embeddings, so the categories are natural **clusters**. Level 3 builds a small index over them at the start of the batch (it's part of the timed work), then uses it for every query.

**Building the index** (O(n · d), about as much work as 3 level-1 queries):

1. For each category, the **centroid**: the mean of its members' embeddings.
2. For each product, its distance to its own centroid, `|x − c|`.
3. List the products category by category, each category sorted by `|x − c|`.

**The bound.** For any query q, product x and centroid c, the **triangle inequality** says the direct path is never longer than a detour:

```
|q − c| ≤ |q − x| + |x − c|        so        |q − x| ≥ |q − c| − |x − c|
|x − c| ≤ |x − q| + |q − c|        so        |q − x| ≥ |x − c| − |q − c|
```

Together: **|q − x| ≥ | |q − c| − |x − c| |**. We know `|q − c|` (one distance per category, 125 per query) and `|x − c|` (precomputed). So without touching x's embedding at all, we know a lower bound on its distance. If that bound is bigger than the current 10th-best distance, x can't make the list.

**Using it.** A product is only worth measuring if `|x − c|` is within `limit` of `|q − c|`, where `limit` is the current 10th-best (real, not squared) distance. Because each category is sorted by `|x − c|`, those products form one contiguous range: a binary search finds its start, and the loop stops at its end. For a far-away category, the range is empty or holds only the odd misfiled product, and the whole category is skipped in one binary search.

We visit the query's closest category first. It fills the heap with good candidates right away, so `limit` is tight before we look at the other 124.

### Exact, not approximate

Every product we skip is *proven* to be farther than the 10th-best result. So the answers are the same as brute force, tie-breaks included. The usual floating-point caution applies: the bound is computed from rounded distances (errors around 1e-5 here), so we only skip when it beats the limit by a clear margin of 0.001. The final distances still come from the same additions in the same order as levels 1 and 2.

| Per query | Level 1 | Level 2 | Level 3 |
|---|---|---|---|
| Products measured | 25,000 | 25,000 (≈ 9.5 dims each) | about 450, plus 125 centroids |
| Time for 200 queries | ~115 ms | ~29 ms | ~4 ms |

Level 3 is about **25–30× faster** than the original, including building the index. About 1.6 ms of its 4 ms is the build; a service that keeps the index between batches would answer the 200 queries in about 2.5 ms.

### What real vector search does

- **When there are no categories,** cluster the vectors yourself with **k-means**. That's the IVF ("inverted file") index in FAISS, pgvector's `ivfflat`, and many others: about √n clusters, each query scans only the nearest few.
- **Most vector databases are approximate.** FAISS's IVF with `nprobe`, and graph indexes like **HNSW** (pgvector, Qdrant, Weaviate, Elasticsearch), don't prove anything: they search the most promising part of the index and accept that maybe 1 in 20 true neighbours is missed. That **recall** trade-off buys another 10–100× at millions of vectors, where exact pruning stops working well.
- **High dimensions hurt pruning.** With 768-dimensional text embeddings, distances bunch together and triangle-inequality bounds get weak. That's why exact methods like this one work best on well-clustered data and moderate dimensions, and why approximate search took over.
- **Real categories are messier than this data.** About 1% of our products are filed in the wrong category; the sorted ranges handle them (each one is just an extra candidate when its true neighbourhood is searched), but if a category is really several groups, k-means clusters prune better.
