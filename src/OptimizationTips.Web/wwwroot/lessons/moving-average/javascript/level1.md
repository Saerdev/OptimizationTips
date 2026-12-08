### The original: filter everything, for every point

`map` over the samples; for each one, `filter` the requests in its 5-minute window and `reduce` them to an average. It reads like the spec, it handles uneven gaps between requests (the window is based on timestamps), and the first few points simply average whatever data exists so far.

The problem is the `filter`. It doesn't know the samples are in time order, so to find the ~300 requests in one window it calls your arrow function for **every** request in the array, including the thousands that are hours away. Then it allocates a new array to hold the ~300 that matched, just so `reduce` can walk them once and throw the array away.

### Adding it up

At the default size (4,000 requests):

- 4,000 points × 4,000 samples = **16 million** calls to the filter callback, each reading two properties.
- 4,000 temporary arrays of ~300 elements, plus **1.2 million** `reduce` callback calls.

That's **O(n²)**: double the time range on the chart and the work goes up 4×. Try 8,000 requests. The ticket's "fine for 10 minutes, hangs for 4 hours" is exactly this curve: 10 minutes is ~600 points (360,000 callback calls), 4 hours is ~14,000 points (200 million).

> **Spot it in code review:** `filter`, `find`, `some` or `reduce` over the **whole** array, inside a `map`/`forEach`/loop over that same array. A fixed-size window written as `samples.slice(i - w + 1, i + 1).reduce(...)` is better (it only copies the window) but still O(n × w) with an allocation per point.

Press **Run** to see the timing, then move on to level 2.
