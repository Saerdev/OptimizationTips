### A plain loop per tile, cheapest test first

Same data, same 324 passes. What changes is the work done per visit:

- **One pass, no temporary arrays.** A single `for` loop tests all the filters and adds the amount on the spot. No callbacks, no intermediate arrays for the garbage collector.
- **The filter is read once.** `from` and `to` become plain numbers (`getTime()`) before the loop, and `region` and `status` are copied into local constants.
- **The best test goes first.** The date range is two number comparisons, and it rejects the most orders: for a 7-day tile, more than 99% of them. The string comparisons run only for orders that already passed it.
- **No `Map.groupBy`.** Monthly tiles add straight into an array slot: `year * 12 + month`, minus the first month.

| | Per page load at 600,000 orders |
|---|---|
| Level 1 | 194M visits × up to 3 callbacks, 882 temporary arrays, 54 `Map.groupBy`s |
| Level 2 | 194M visits × (1 date compare, usually nothing else) |

Still **O(t·n)**, but a smaller constant. For a page with a handful of tiles, this is where you'd stop.

### What's still slow

The loop is tiny now, but it still visits **194 million objects** spread across the heap, and every visit follows two references: one to the order, and one from the order to its `Date`. The CPU spends most of its time waiting for those cache lines to arrive, just to compare one number.

To go faster, we have to stop walking the objects over and over.
