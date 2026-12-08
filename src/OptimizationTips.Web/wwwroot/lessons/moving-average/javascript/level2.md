### Only look at the window

The samples come from the metrics store **in time order**. So the requests in a point's window aren't scattered through the array: they're the run of samples *right before it*. Start at the current point, walk backwards adding latencies, and stop at the first sample that's more than 5 minutes old. Everything further back is older still.

```js
while (j >= 0 && samples[j].timestampMs > start) {
  sum += samples[j].latencyMs;
  j--;
}
```

The count falls out for free (`i - j`), and `sum / count` gives exactly the same number as level 1: both add up the same whole numbers, so there's no rounding difference.

| | Work per point (4,000 requests) |
|---|---|
| Level 1 | 4,000 callback calls, a new ~300-element array, ~300 more callback calls |
| Level 2 | ~300 additions in a plain loop, no allocation |

### O(n × w)

Each point now costs the size of its window, *w*, instead of the size of the whole series: about 1.2 million additions in total, and no garbage for the collector. Doubling the time range now doubles the work instead of quadrupling it.

It's still wasteful, though. Two neighbouring points share ~299 of their ~300 samples, and we add all of them up again from scratch. Make the window an hour and the cost goes up 12×.

> **The catch:** this relies on the samples being sorted by time. If they might not be, sort them once up front (`samples.toSorted((a, b) => a.timestampMs - b.timestampMs)`), which is still far cheaper than level 1.
