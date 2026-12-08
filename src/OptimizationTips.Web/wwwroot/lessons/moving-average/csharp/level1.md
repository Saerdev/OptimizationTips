### The original: filter everything, for every point

Read it out loud and it's the spec: *for each request, take the requests in its 5-minute window and average their latency.* It even gets the tricky parts right: the window is based on timestamps, so uneven gaps between requests are handled, and the first few points (before 5 minutes of data exist) simply average whatever is there.

The problem is the `Where`. It has no idea the samples are in time order, so to find the ~300 requests in one window it checks **every** request in the list, from the first to the last, including the thousands that are hours away.

### Adding it up

At the default size (4,000 requests):

- 4,000 points × 4,000 samples checked = **16 million** calls to the `Where` lambda, each one reading two timestamps through a delegate.
- About 300 of each 4,000 pass the filter and go through the `Average` selector: another **1.2 million** delegate calls.
- Plus a new `Where` iterator and two closures allocated per point.

That's **O(n²)**: double the time range on the chart and the work goes up 4×. Try 8,000 requests. The ticket's "fine for 10 minutes, hangs for 4 hours" is exactly this curve: 10 minutes is ~600 points (360,000 checks), 4 hours is ~14,000 points (200 million checks).

> **Spot it in code review:** a `Where`, `Count(predicate)`, `Any` or `Sum` over the **whole** collection, inside a loop over that same collection. A fixed-size window written as `Skip(i).Take(w)` over a streamed `IEnumerable` has the same problem: `Skip` has to walk past the first `i` items every time.

Press **Run** to see the timing, then move on to level 2.
