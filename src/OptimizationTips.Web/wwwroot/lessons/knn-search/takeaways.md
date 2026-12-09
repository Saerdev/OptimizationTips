## Takeaways

- **Don't sort to keep k.** A bounded heap of the best k does O(n log k) work and stores k items, instead of storing and ordering all n.
- **The k-th best is a bound.** Once you have k candidates, the worst of them tells you what a newcomer has to beat. Use it to stop computing a distance as soon as the partial sum is past it.
- **Skip without looking.** A lower bound that doesn't need the candidate's data (here the triangle inequality, from precomputed distances to a centroid) lets you skip whole groups of candidates without touching their memory.
- **Cluster first, then search the few clusters that matter.** Existing groupings (categories) or k-means clusters turn a scan of everything into a scan of the neighbourhood. This is the idea behind IVF indexes in FAISS and pgvector.
- **Exact pruning needs care.** Skip only when the bound is strictly worse, with a margin for floating-point rounding, and keep the tie-break consistent. Then the answers are provably identical to brute force.
- **At scale, search is usually approximate.** HNSW and IVF with a few probes trade a little recall for a lot of speed. Know whether your product needs the exact 10 or 10 very good ones.

### When *not* to bother

For a few thousand vectors, level 2 (or even level 1) answers in well under a millisecond; an index is just more code. If your vectors already live in a database with vector search (pgvector, Elasticsearch, Redis, a hosted vector DB), use its index rather than building one. And building an index costs time: for a single query, scanning everything once is cheaper than clustering first.
