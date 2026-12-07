### Only keep the 10 you need

A score that's outside the top 10 can never get back in, because the scores above it don't go away. So we only need to keep 10 numbers, and we need quick access to the *smallest* of them (the current 10th place). That's a **min-heap**.

JavaScript doesn't ship one, but it's short. The heap is an array where `items[i]` is never bigger than its children at `2i + 1` and `2i + 2`, so the minimum is always `items[0]`:

- `push` appends at the end and *sifts up*: swap with the parent while the parent is bigger.
- `replaceTop` overwrites the minimum and *sifts down*: swap with the smaller child while it's smaller.

Each is at most log₂(10) ≈ 3 steps.

### Why it's so fast

For each arrival: if the heap isn't full, push. Otherwise compare with `peek()`. Most new scores aren't in the top 10, so they cost **one comparison**. After *i* scores, a random new score makes the top 10 with probability 10/*i*: over 4,000 arrivals only about **70** touch the heap.

| | Total work at 4,000 scores |
|---|---|
| Level 1 | ~8,000,000 comparator calls |
| Level 2 | ~50,000 comparisons, ~4,000,000 numbers shifted |
| Level 3 | ~4,000 comparisons + ~70 tiny sifts |

That's **O(n log k)** time and **O(k)** memory. The per-arrival cost no longer grows with the stream. Press **Benchmark** to compare all three.

### Why not just a sorted 10-element array?

For k = 10 that works fine too: keep 10 numbers sorted, and insert with a short loop when a score beats the smallest. The heap's advantage shows when k grows (top 1,000), since it stays O(log k) per insert instead of O(k). Either way the big win is the same: **don't keep what you'll never read**.
