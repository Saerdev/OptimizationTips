### Don't build what you don't need

Level 2 still does more work than the question requires. `ToLookup` allocates a group (an internal array of `Order` references) for every customer, and then `Sum` runs a LINQ iterator over each group. But we never need the orders themselves, only a running total.

So this version keeps one `decimal` per customer and adds to it as it walks the orders **once**:

- `new Dictionary<int, decimal>(customers.Count)` sizes the table up front. A dictionary that starts small has to *rehash*, copying everything into a bigger table, several times as it grows.
- `CollectionsMarshal.GetValueRefOrAddDefault` returns a `ref` to the value's slot inside the dictionary, adding a `0` if the key is new. That is **one** hash lookup per order. The common alternative

  ```csharp
  if (totals.ContainsKey(id)) totals[id] += amount; else totals[id] = amount;
  ```

  hashes the key two or three times.
- No LINQ: no delegate call per item, no iterator objects.

The complexity is still O(c + o), the same as level 2. Big-O tells you how code *scales*; constant factors like allocations and extra hashing decide how fast it is at a given size. Expect roughly 2–4× here.

> `GetValueRefOrAddDefault` is an advanced API. Don't keep the `ref` around after adding to the dictionary, because a resize moves the slot. For everyday code, `TryGetValue` followed by an assignment is perfectly good.
