### Dense ids: the accumulator is an array

Campaign ids are **dense**: every id is between 0 and 1,999. When the key is a small integer like that, a dictionary is doing work we don't need (hashing, bucket lookups, collision checks). An array indexed by the id does the same job:

```csharp
var totals = new long[Harness.Campaigns * Fields];   // 2,000 campaigns × 4 counters = 64 KB
for (int i = start; i < end; i++)
{
    var e = events[i];
    int at = e.CampaignId * Fields;
    totals[at + (int)e.Kind]++;            // impressions, clicks or conversions
    totals[at + Cost] += e.CostMicros;
}
```

The `EventKind` value doubles as the counter's position (Impression = 0, Click = 1, Conversion = 2), so there's no `switch` either. Each event is now two array writes into a 64 KB block that stays in the core's own L2 cache. The merge adds 8 arrays element by element, a loop the JIT turns into straight-line arithmetic.

| Per event | Level 2 | Level 3 |
|---|---|---|
| Find the counters | hash the id, find the bucket, compare | one multiply |
| Update | through a `ref` into the dictionary entry | two array writes |

### False sharing: why each partition allocates its own array

A tempting variation is one shared array with a slot per partition, `long[partitions]` or `long[partitions, fields]`, because "each core only writes its own slot". It's correct, and it's slow: neighbouring slots sit in the same 64-byte **cache line**, and caches work in whole lines. When core 0 writes its slot, core 1's copy of that line is invalidated, even though core 1 never touches core 0's slot. The line bounces between cores on every write, exactly as in level 1, without any data actually being shared. That's **false sharing**.

Here each partition allocates its own 64 KB array, *inside* the partition. Two separate arrays can only share a cache line at their very edges, a couple of lines out of the 1,000 in each 64 KB block. If you ever do need per-worker slots in one array, pad them at least 64 bytes (8 `long`s) apart.

### What the numbers here don't show

In the browser, and with `HOTPATH_SINGLE_THREAD=1`, all three levels run on one thread, so what you're measuring is how much less *work* each level does. Natively on 8 cores, in a quiet run, we measured roughly 83 ms, 4.2 ms and 1.0 ms for the three levels at the default size: level 1 barely benefits from its threads, while levels 2 and 3 run about 3–4× faster than they do single-threaded. (Not 8×: the merge is serial, starting workers costs a few microseconds, and at 1 ms the job is close to how fast memory can stream 48 MB of events.)

### The trade-offs

The array version needs ids that are small and dense. If campaign ids were arbitrary 64-bit numbers, or there were millions of campaigns and each batch only touched a few, keep the per-partition dictionaries (level 2), or map ids to dense indexes once, up front. Each partition's array also costs memory: `partitions × campaigns × 4 × 8` bytes, fine at 2,000 campaigns, not at 2 million.
