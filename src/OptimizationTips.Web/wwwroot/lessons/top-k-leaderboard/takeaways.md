## Takeaways

- **Sorting inside a loop is a red flag.** Sorting is O(n log n). Do it once per item and the whole loop is O(n² log n), even though each line looks harmless.
- **If the data is already sorted, insert, don't re-sort.** Binary search finds the spot in O(log n) comparisons. The insert still shifts the elements after it, but that's a fast block copy.
- **Only keep what the question needs.** "The 10th best" needs the 10 best, not all of them. A min-heap of size k answers "top k" over a stream in O(n log k) with O(k) memory, and for most arrivals it's a single comparison.
- **Know your built-in heaps.** .NET has `PriorityQueue<TElement, TPriority>` (a min-heap). JavaScript has none, but a small one is about 30 lines, and for a tiny k a sorted 10-element array works just as well.
- **The same pattern answers many questions:** top-N products by sales, the 100 slowest requests in a log, the nearest k results in a search.

### When *not* to bother

If the list is small and sorted rarely (a settings page, a table of 50 rows sorted when the user clicks a column header), sort it and move on; that's what `OrderBy` and `sort` are for. And if the scores live in a database, `ORDER BY Points DESC LIMIT 10` on an indexed column is the real answer. The heap is for when you're processing a stream, or a big in-memory collection, and only care about its top few items.
