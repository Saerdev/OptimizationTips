### A plain loop per tile, cheapest test first

Same data, same `decimal`s, same 324 passes. What changes is the work done per visit:

- **No delegates, no iterators.** One `foreach` over `CollectionsMarshal.AsSpan(orders)`, which walks the list's internal array directly.
- **The filter is read once.** `from`, `to`, `region` and `status` are copied into locals before the loop, instead of being read through the captured `tile` on every call.
- **The best test goes first.** The date range is two `DateTime` comparisons (each is really one comparison of 64-bit ticks), and it rejects the most orders: for a 7-day tile, more than 99% of them. The string compare runs last, only for orders that already passed the cheap tests.
- **No `GroupBy`.** Monthly tiles add straight into a `decimal[]` slot: `year * 12 + month`, minus the first month.

| | Per page load at 100,000 orders |
|---|---|
| Level 1 | 32.4M visits × (up to 3 delegate calls, string compare first) + 54 `GroupBy` tables |
| Level 2 | 32.4M visits × (1 date compare, usually nothing else) |

Still **O(t·n)**, but a much smaller constant. That's a solid win for a small change, and for a page with a handful of tiles it's where you'd stop.

### What's still slow

The loop is now tiny, but it still visits **32.4 million objects**, scattered across the heap. Reading `o.CreatedAt` means following the reference and fetching the cache line it sits on, just to compare 8 of its 64 bytes. The CPU spends most of its time waiting for memory, not computing. And the matches are still added as `decimal`.

To go faster, we have to stop walking the objects over and over.
