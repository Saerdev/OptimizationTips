### The original: re-rank everyone, every time

*Push the score, sort the leaderboard, read 10th place.* It's correct, and `sort` with a comparator is the first tool most of us reach for. The problem is that it runs once **per arrival**, over the whole array.

### What V8 actually does here

V8 sorts with **TimSort**, which looks for runs of already-ordered elements. Our array is sorted except for the one score we just pushed, so TimSort is smart enough not to do a full O(n log n) sort. It still has to:

- walk the entire array calling your comparator to discover that it's sorted: about **n calls**, each one a JavaScript function call reading two `points` properties;
- copy the elements into a temporary work array and back again.

So each arrival costs O(n), and the whole stream is **O(n²)**. In engines (or languages) without an adaptive sort, it's O(n² log n).

### Adding it up

At the default size (4,000 scores) that's roughly 4,000 × 2,000 ≈ **8 million comparator calls**, plus the copying, to produce 4,000 numbers. Each arrival is slower than the one before it, which is exactly the "falls behind as the tournament goes on" symptom from the ticket. Switch to 10,000 scores: 2.5× the data, roughly 6× the time.

> **Spot it in code review:** `sort`, `toSorted`, `Math.max(...array)`, or a spread copy of the whole array inside a loop that keeps adding to that array.

Press **Run** to see the timing, then move on to level 2.
