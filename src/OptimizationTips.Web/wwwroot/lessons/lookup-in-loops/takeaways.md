## Takeaways

- **A search inside a loop is a nested loop.** `Where`, `First`, `Single`, `Any`, `Count(predicate)`, `Contains` on a `List`, and JavaScript's `filter`, `find`, `some` and `includes` each walk the collection. Put one inside a loop over another collection and the work is the product of the two sizes.
- **Test data hides it.** 20 customers × 200 orders is 4,000 comparisons, instantaneous. 50,000 customers × 500,000 orders is 25 *billion*.
- **Build an index once, then look things up.** `ToLookup`, `GroupBy` + `ToDictionary`, `Dictionary`, `HashSet`, `Map`, `Set`. One pass to build it, then each lookup is O(1).
- **If you only need an aggregate, don't build groups at all.** Accumulate running totals in a single pass.
- **Small dense integer keys can index an array directly.** It's the fastest "hash table" there is, but only when the key range is small and known. Measure before reaching for it.

### When *not* to bother

If both collections are guaranteed tiny (a dozen items, say a list of enum-like settings), the nested loop is perfectly fine and arguably clearer. And if the data lives in a database, the real fix is usually to let the database do it: `GROUP BY CustomerId` in SQL, or a projection with `GroupBy` in an Entity Framework query, instead of loading every order into memory.
