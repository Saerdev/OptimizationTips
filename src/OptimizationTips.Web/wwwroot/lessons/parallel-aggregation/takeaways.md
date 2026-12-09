## Takeaways

- **Shared writes serialize parallel code.** A lock, a `ConcurrentDictionary` or an `Interlocked` counter touched by every iteration makes the cores take turns. Thread-safe means correct, not fast.
- **Partition, then merge.** Give each worker a contiguous slice and its own accumulator, with no sharing in the hot loop, and combine the partial results once at the end.
- **Make the merge order-independent.** Integer sums, counts, min and max merge the same in any order. Floating-point sums don't: merge in partition order if results must be reproducible.
- **Beware false sharing.** Per-worker counters that sit next to each other share a cache line and bounce between cores. Allocate each worker's accumulator separately, or pad slots 64 bytes apart.
- **Dense ids are array indexes.** When keys are small integers, an array beats a dictionary, and a per-partition array merges with a simple element-wise loop.
- **Most of the win here isn't the cores.** Even on one thread, removing per-item delegates, allocations and thread-safe bookkeeping made the job dozens of times faster. Fix the single-threaded work first, then parallelize.

### When *not* to bother

For a few thousand items, a plain loop is faster than any parallel version: starting workers and merging costs microseconds that small inputs can't win back. In a web server, the cores are usually already busy serving other requests, so parallelizing one request rarely helps throughput. And if the work per item is large and independent (resizing images, calling a model), a shared `ConcurrentDictionary` for the results is perfectly fine: contention only hurts when the shared update is most of the work.
