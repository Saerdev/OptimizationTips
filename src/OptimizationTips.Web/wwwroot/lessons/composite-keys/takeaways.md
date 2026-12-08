## Takeaways

- **A string key is not free.** `$"{a}-{b}"` formats both numbers, allocates a new string, and then the dictionary hashes and compares it character by character. In a hot loop that's most of the work.
- **Use the values themselves as the key.** In C#, a `ValueTuple` (`(int, int)`) or a `readonly record struct` gives you equality and hashing with no allocation. Avoid `Tuple<int, int>` and plain `record` classes for this: they're heap objects.
- **Look up once.** `TryGetValue` + indexer set hashes the key twice. `CollectionsMarshal.GetValueRefOrAddDefault` (C#) does it once; in JavaScript, a typed array avoids the question entirely.
- **Small IDs can be packed into one number,** `a * width + b`, as long as you can promise `b < width`. Watch the hash: a long packed with `<< 32` hashes to `a ^ b` in .NET, which collides badly when both IDs are small.
- **A small, dense key space is an array.** Grids, seat maps, (store, product) tables with a few thousand cells: a flat array indexed by `row * width + column` beats any hash table.
- **Strings as keys are fine when the key *is* a string** (an email, a SKU code from an external system), or when the lookup isn't in a hot path. The problem is building a string just to combine numbers, over and over.

### When *not* to bother

If the code runs a few hundred times per request, string keys cost microseconds and nobody will ever notice; readability wins. The same goes for keys that are logged, serialized or sent to a cache like Redis, which needs a string anyway (build it once, at the edge, not per lookup). Reach for tuples whenever you're about to glue IDs together, since they're just as readable, and save packing and flat arrays for the loops a profiler has actually pointed at.
