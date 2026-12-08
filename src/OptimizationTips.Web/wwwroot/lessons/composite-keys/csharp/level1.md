### The original: a brand-new string for every sale

A dictionary needs one key, we have two IDs, so we glue them together: `$"{sale.StoreId}-{sale.ProductId}"`. The dash matters (without it, store 1 / product 23 and store 12 / product 3 would both become `"123"`), and with it the key is unique. Correct, readable, and the first thing most of us write.

Now look at what that one line costs, **per sale**:

1. **Formatting.** Each `int` is turned into decimal digits, one division by 10 per digit, into a temporary buffer.
2. **An allocation.** The result is a new `string` object on the heap, around 30–40 bytes. At the default size that's 500,000 strings, roughly **18 MB of garbage** that the GC has to clean up, all to describe just 10,000 distinct pairs.
3. **Hashing, twice.** `TryGetValue` hashes every character of the key to find its bucket, then compares the key character by character with the one already stored there. Then `unitsSold[key] = after` does **the same work again** to store the result.

The dictionary lookup itself is O(1), so the whole job is O(n), and big-O won't warn you about any of this. It's all constant factor: a few dozen nanoseconds per sale that has nothing to do with the actual business logic (one addition and one comparison).

### Why it matters here

This code sits in the hottest loop of the service: it runs once for every sale in the chain. Anything you do in a loop like that is multiplied by the size of the feed, and "allocate a string" is far more expensive than "add two numbers".

> **Spot it in code review:** string interpolation, `string.Concat`, `+` or `ToString()` used to build a dictionary key (or a cache key, or a `HashSet` entry) inside a loop.

Press **Run** to see the timing, then move on to level 2.
