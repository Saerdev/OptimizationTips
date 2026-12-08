### Only look at the window

The samples come from the metrics store **in time order**. That one fact changes everything: the requests in a point's window are not scattered through the list, they are the run of samples *right before it*. So start at the current point and walk backwards, adding latencies, until a sample is more than 5 minutes old. Then stop, because everything further back is older still.

```csharp
while (j >= 0 && samples[j].TimestampMs > start)
{
    sum += samples[j].LatencyMs;
    j--;
}
```

The count falls out for free (`i - j`), and the average is `(double)sum / count`, the same calculation LINQ's `Average` does internally, so the results match level 1 to the last bit.

| | Samples looked at per point (4,000 requests) |
|---|---|
| Level 1 | all 4,000, through a delegate |
| Level 2 | ~300 (the window itself), plain loop |

### O(n × w)

Each point now costs the size of its window, *w*, instead of the size of the whole series. With ~300 samples per window that's about 1.2 million additions in total instead of 16 million delegate calls, and no allocations. And it no longer gets worse as the chart covers more time: 8,000 requests is twice the work, not four times.

It's still not ideal, though. Two neighbouring points have almost identical windows (they share ~299 of their ~300 samples) and we add all of them up again from scratch. If on-call switches to a 1-hour window, *w* is 12× bigger and so is the cost.

> **The catch:** this relies on the samples being sorted by time. If they might not be, sort them once up front (O(n log n)), which is still far cheaper than level 1.
