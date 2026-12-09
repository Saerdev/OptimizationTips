### Partition, accumulate locally, merge once

The fix is to stop sharing. Split the events into one **contiguous slice per core**, and give each slice its own accumulator:

```csharp
int partitions = Environment.ProcessorCount;
var local = new Dictionary<int, Totals>[partitions];

Harness.ForEachPartition(partitions, p =>
{
    int start = (int)((long)events.Length * p / partitions);
    int end = (int)((long)events.Length * (p + 1) / partitions);
    var totals = new Dictionary<int, Totals>();
    for (int i = start; i < end; i++) { /* add events[i] to totals */ }
    local[p] = totals;
});
```

Inside the loop nothing is shared, so nothing needs to be thread-safe: a plain `Dictionary` with a mutable `Totals` struct, updated in place through `CollectionsMarshal.GetValueRefOrAddDefault`. No locks, no retries, no new object per event, and no delegate call per event either: the delegate is called once per partition, not once per item.

When every partition is done, one thread **merges**: it adds the 8 partial dictionaries (at most 2,000 entries each) into one. Merging is a few thousand additions against millions of events, so it costs next to nothing.

| At 4,000,000 events | Level 1 | Level 2 |
|---|---|---|
| Shared writes in the hot loop | every event | none |
| Delegate calls | 8,000,000 | 8 (one per partition) |
| Allocated | ~864 MB | ~4 MB (the partial dictionaries) |
| Merge work | none | 8 × ≤ 2,000 entries |

### Does the order of the merge matter?

The partitions finish in whatever order the scheduler likes, so the merge must give the same answer in any order. It does because the totals are **integer sums**: integer addition is associative and exact. With `double` sums, adding the partials in a different order can change the last digits; if you need reproducible floating-point results, merge the partitions in index order (as this code does, `foreach` over `local`), not in completion order.

### Why `local[p] = totals` is safe

Each partition writes exactly one array slot, its own, exactly once, at the end. `Parallel.For` returning guarantees those writes are visible to the merging thread. Writing a running counter into a shared array *in the hot loop* would be a different story; see level 3.

### What it costs

A little more code: a partition loop and a merge step. And the partitions must be independent: this works because adding up events doesn't care which slice an event was in. In the browser the 8 partitions run one after another, which is why this level is still much faster there: most of the gain comes from removing the per-event allocations, delegate calls and thread-safe bookkeeping, not from the cores.
