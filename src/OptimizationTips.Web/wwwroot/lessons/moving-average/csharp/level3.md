### Slide the window

Moving from one point to the next, the window changes very little: **one** sample enters (the new request) and a few old ones fall off the back. So don't recompute the sum; update it:

```csharp
sum += samples[i].LatencyMs;                    // the new sample enters
while (samples[oldest].TimestampMs <= start)    // old samples leave
{
    sum -= samples[oldest].LatencyMs;
    oldest++;
}
```

The window is always `samples[oldest..i]`, and both `oldest` and `i` only move forward. That's the **two-pointer** (or *sliding window*) pattern.

### Why it's O(n), even with a loop inside a loop

The inner `while` looks like it could make this O(n × w) again, but count how often it runs *in total*: every sample is subtracted at most once, when it leaves the window, and `oldest` never goes back. So across the whole series there are at most *n* additions and *n* subtractions: about **8,000 steps** at the default size, no matter how big the window is.

| | Total work at 4,000 requests |
|---|---|
| Level 1 | ~16,000,000 delegate calls + 4,000 iterators |
| Level 2 | ~1,200,000 additions |
| Level 3 | ~4,000 additions + ~4,000 subtractions |

A 1-hour window costs the same as a 5-minute one. Press **Benchmark** to compare all three.

### Keep the running total exact

A running sum has a trap: with floating-point values, `sum += x; ... sum -= x;` doesn't always get you back exactly where you started. Over millions of updates the rounding errors pile up and the line slowly drifts away from the true average. Here the latencies are whole milliseconds, so the sum is a `long`: integer addition and subtraction are exact, and the result is bit-for-bit identical to levels 1 and 2. Only the final division is floating-point.

If your values really are `double`s, either accept a tiny drift, use `decimal`, or recompute the sum from scratch every few thousand points to reset the error.

### What about a rolling max?

A sum can "un-add" a value that leaves the window; a maximum can't "un-max" one. The sliding-window version of max/min uses a **monotonic deque**: a queue of candidates kept in decreasing order, where each new sample evicts every smaller one from the back. It's still O(n) overall, by the same "each item enters and leaves once" argument.
