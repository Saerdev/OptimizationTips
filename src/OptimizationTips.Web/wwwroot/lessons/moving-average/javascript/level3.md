### Slide the window

From one point to the next, the window barely changes: **one** sample enters (the new request) and a few old ones fall off the back. So don't recompute the sum; update it:

```js
sum += samples[i].latencyMs;                     // the new sample enters
while (samples[oldest].timestampMs <= start) {   // old samples leave
  sum -= samples[oldest].latencyMs;
  oldest++;
}
```

The window is always `samples[oldest..i]`, and both `oldest` and `i` only move forward. That's the **two-pointer** (or *sliding window*) pattern.

### Why it's O(n), even with a loop inside a loop

The inner `while` looks like it could make this O(n × w) again, but count how often it runs *in total*: each sample is subtracted at most once, when it leaves the window, and `oldest` never goes back. Across the whole series that's at most *n* additions and *n* subtractions: about **8,000 steps** at the default size, whatever the window size.

| | Total work at 4,000 requests |
|---|---|
| Level 1 | ~16,000,000 callback calls + 4,000 temporary arrays |
| Level 2 | ~1,200,000 additions |
| Level 3 | ~4,000 additions + ~4,000 subtractions |

A 1-hour window costs the same as a 5-minute one. Press **Benchmark** to compare all three.

### Keep the running total exact

JavaScript numbers are floating-point, and with fractional values `sum += x; ... sum -= x;` doesn't always return exactly to where it started. Over millions of updates the errors pile up and the line drifts from the true average. Here the latencies are whole milliseconds, and doubles represent whole numbers exactly up to 2⁵³ (`Number.MAX_SAFE_INTEGER`), so every add and subtract is exact and the result matches levels 1 and 2 to the last digit.

If your values are fractional (seconds as `0.153`), either store them as integers (milliseconds, or microseconds), accept a tiny drift, or recompute the sum from scratch every few thousand points.

### What about a rolling max?

A sum can "un-add" a value that leaves the window; a maximum can't "un-max" one. The sliding-window max/min uses a **monotonic deque**: a queue of candidates kept in decreasing order, where each new sample evicts every smaller one from the back. It's still O(n) overall, by the same "each item enters and leaves once" argument.
