### A plain loop per tile, cheapest test first

Same data, same 42 passes. What changes is the work done per visit:

- **One pass, no temporary arrays.** A single `for` loop tests all the filters and adds the amount on the spot. No callbacks, no intermediate arrays for the garbage collector.
- **The filter is read once.** `from` and `to` become plain numbers (`getTime()`) before the loop, and `region` and `status` are copied into local constants.
- **The best test goes first.** The date range is two number comparisons, and it rejects the most orders: for a 30-day tile, more than 97% of them. The string comparisons run only for orders that already passed it.
- **No `Map.groupBy`.** Monthly tiles add straight into an array slot: `year * 12 + month`, minus the first month.

| | Per refresh at 400,000 orders |
|---|---|
| Level 1 | 16.8M visits × up to 3 callbacks, 108 temporary arrays, 13 `Map.groupBy`s |
| Level 2 | 16.8M visits × (1 date compare, usually nothing else) |

That's a solid win for a small change, and this is often where you'd stop.

### What's still slow

The loop is tiny now, but it still visits **16.8 million objects** spread across the heap, and every visit follows two references: one to the order, and one from the order to its `Date`. The CPU spends most of its time waiting for those cache lines to arrive, just to compare one number.

To go faster, we have to stop walking the objects altogether.
