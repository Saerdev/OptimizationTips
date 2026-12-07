### Only keep the 10 you need

Scores outside the top 10 can never matter again: once 10 better scores exist, a score can't climb back into the top 10. So throw them away and keep just 10 numbers, in a structure where the *smallest* of them is instantly available. That's a **min-heap**, and .NET has one: `PriorityQueue<TElement, TPriority>`.

For each arrival:

1. Fewer than 10 kept? `Enqueue` it.
2. Otherwise compare it with `Peek()`, the current 10th place. Not better? **Done**, one comparison.
3. Better? `DequeueEnqueue` drops the old 10th place and adds the new score in a single sift, about log₂(10) ≈ 3 steps.

The cutoff is always `Peek()`.

### Why it's so fast

Most arrivals take the "not better" branch. After *i* scores, a random new score makes the top 10 with probability 10/*i*, so across 2,000 arrivals only about **60** of them touch the heap at all. The rest cost one comparison and one `List.Add`.

| | Total work at 2,000 scores |
|---|---|
| Level 1 | ~20,000,000 comparisons, 2,000 new lists |
| Level 2 | ~22,000 comparisons, ~1,000,000 ints shifted |
| Level 3 | ~2,000 comparisons + ~60 small heap updates |

That's **O(n log k)** time and **O(k)** memory, where k = 10. The stream can grow to millions of scores and the per-arrival cost stays flat, which is exactly what a live service needs. Press **Benchmark** to compare all three.

### Gotchas

- `PriorityQueue` is a **min**-heap: `Peek` returns the *lowest* priority. That's what we want here. For a max-heap pass a reversed comparer, e.g. `Comparer<int>.Create((a, b) => b.CompareTo(a))`.
- It's not a sorted list. Enumerating it gives the items in heap order, not ranked order. To display the top 10, copy the 10 items out and sort *those*, which is cheap.
- If you need the full ranking (page 7 of the leaderboard), go back to level 2 or let the database do it.
