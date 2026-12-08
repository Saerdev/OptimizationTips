## Takeaways

- **A filter over the whole collection, inside a loop over that collection, is O(n²).** It doesn't matter that each window is small; the filter doesn't know that and checks everything.
- **Sorted data is a gift.** If the items are in time order, the window is a contiguous run. Find its edges and stop scanning there.
- **Neighbouring windows overlap almost completely.** Instead of recomputing, slide: add the item that enters, remove the items that leave. Each item is touched twice in total, so the whole series is O(n), and the window size no longer matters.
- **Count the inner loop's total, not its worst case.** A `while` inside a `for` is still linear when the inner pointer only moves forward.
- **Running totals need exact arithmetic.** Sum integers (or `long`/`decimal`) so adding and removing cancels exactly; a `double` running sum can drift from the fresh one.
- **The same pattern answers many questions:** rolling counts ("requests in the last minute" for rate limiting), moving sums in finance, "longest stretch under budget", and, with a monotonic deque, rolling max/min.

### When *not* to bother

If you compute one window (the current 5-minute average for a status badge), just sum it; there's nothing to slide. If the series is a few hundred points, level 2 is perfectly fine and easier to read. And if the data lives in a time-series database or SQL, let it do the work: window functions like `AVG(...) OVER (ORDER BY ts RANGE BETWEEN INTERVAL '5 minutes' PRECEDING AND CURRENT ROW)` are built for exactly this.
