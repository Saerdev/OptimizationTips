### When keys are small integers, use an array

A `Dictionary<int, ...>` still has to hash the key, find a bucket, and compare entries. But customer IDs from a database identity column are **dense**: 1, 2, 3, … up to roughly the number of customers. When that's true, the ID *is* a perfect array index:

```csharp
var totals = new decimal[maxId + 1];
totals[order.CustomerId] += order.Amount;   // no hashing, just an offset
```

Two smaller tweaks come along:

- **`CollectionsMarshal.AsSpan(list)`** lets `foreach` walk the list's backing array directly. A `List<T>` enumerator checks on every step that the list hasn't been modified; a span doesn't need to.
- **`(uint)id < (uint)length`** is a single comparison that rejects both negative and too-large IDs, so a stray order for an unknown customer can't crash the report.

Compare with level 1: same answer, a fraction of a percent of the work.

### Know when this trick is wrong

The array is sized by the *largest* ID, not by the number of customers. If IDs are sparse (GUIDs, IDs like 1 and 9,000,000, or a few customers left after years of deletions) you'd allocate an enormous, mostly empty array. Use it when you **know** the key range is small; otherwise level 3 is the right answer. And measure: an optimization that makes code harder to read has to earn its place.
