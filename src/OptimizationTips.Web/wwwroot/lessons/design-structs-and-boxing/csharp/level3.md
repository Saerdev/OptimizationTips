### The key is an index: a dense table instead of a dictionary

**The structure change:** the dictionary of `Series` objects becomes a `MetricsTable` of flat arrays, indexed by the key itself.

Service ids come from the registry and run from 0 to 63, and a status class is 1 to 5. So every possible key has a fixed position:

```csharp
public int Slot => (Caller * Harness.Services + Callee) * StatusClasses + (int)StatusClass;
```

That's 64 × 64 × 6 = 24,576 slots. `CallKey` keeps its `IEquatable` implementation from level 2 (other code may still use it as a key) and gains `Slot` and `FromSlot`.

`Aggregator.cs` changes shape:

- **Per-slot totals in arrays.** `counts[slot]++`, `totalMicros[slot] += micros`, a max: no hash, no bucket, no `Equals`, and no `Series` object or `List<Latency>` per row.
- **Samples in two flat `int[]`s.** `Record` appends the slot and the latency for each call, in arrival order.
- **Grouping with a counting sort.** `Summaries` turns the counts into start offsets and copies each latency into its slot's run of one `grouped` array: two linear passes, and every row's samples are now contiguous.
- **Select instead of sort.** The dashboard only shows the p95, which is one rank. `Select` is a quickselect: partition the run around a pivot and keep only the side that holds that rank. That's linear on average, instead of sorting every row.

`Record<T>(in T) where T : struct, IMeasurement` stays exactly as in level 2, so the extension point and the no-boxing guarantee survive the redesign.

| At 200,000 calls | Level 2 | Level 3 |
|---|---|---|
| Hash + dictionary probe per call | 1 | 0 (a multiply and an add) |
| Heap objects per row | `Series` + `List` + its array | 0 (24,576-slot arrays, shared) |
| Comparisons for the percentiles | ≈ 1.7 million (full sorts) | a few hundred thousand (selection) |
| Time per run (native) | ≈ 9.5 ms | ≈ 2.2 ms |

About **4×** over level 2 and about **140×** over the original. This carries over to the browser: what level 3 removed is instructions (hashing, probing, comparing, method calls), and the interpreter pays for each one.

### What it costs

This is the level that gives something up. The table only works because the ids are small and dense: it has a slot for every *possible* key whether or not it's used, and adding a dimension (a region, say) multiplies its size. Ids that are names or GUIDs need a mapping step first, or the level 2 dictionary. And it's harder to read: arrays indexed by a computed slot, a counting sort and a quickselect, where level 2 said "a list of samples per series". Level 2 is the right default; level 3 is for the hot path where the key really is a handful of small numbers.
