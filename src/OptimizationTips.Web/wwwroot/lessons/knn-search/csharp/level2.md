### Keep the best 10 in a heap, and stop measuring early

**A bounded heap.** Instead of collecting all 25,000 results, keep the best 10 seen so far in a `PriorityQueue` whose top is the **worst** of those 10 (farthest, and on a tie the higher id). For each product:

- If the heap has fewer than 10, add it.
- Otherwise compare it with the top. If it's worse, it's out; if it's better, `EnqueueDequeue` swaps it in and drops the old worst in one O(log k) step.

At the end the heap hands out the worst first, so we fill the result array from the back. The comparison uses the same tie-break as level 1 (distance, then id), so the results are identical. This is the top-k technique from the leaderboard lesson.

**Early exit.** The heap also tells us the current 10th-best distance, `worst`. A squared distance is a sum of squares, and squares are never negative, so the running sum only ever grows. As soon as it passes `worst`, the product can't make the list, and the remaining dimensions don't matter:

```csharp
float d = query[i] - e[i];
sum += d * d;
if ((i & 7) == 7 && sum > worst) { tooFar = true; break; }
```

We check every 8 dimensions rather than every one, so the check doesn't cost more than it saves. And we only skip when the partial sum is **strictly** greater: a product at exactly the 10th distance could still win the tie on a lower id. A product we finish measuring gets exactly the same distance as in level 1, because the additions happen in the same order.

### What it saves

| Per query | Level 1 | Level 2 |
|---|---|---|
| Distances started | 25,000 | 25,000 |
| Dimensions measured, on average | 32 | about 9.5 |
| Results stored and ordered | 25,000 | at most 10 |

Once the first few hundred products have filled the heap with good candidates, most products from other categories are rejected at the first check, after 8 dimensions. About **29 ms** instead of 115 ms: **4× faster**, same answers.

### Still visiting everyone

The total is still O(q · n · d′), where d′ is the dimensions measured before giving up. Every query still touches all 25,000 products, loading at least one cache line of each embedding. To go further, we have to skip products **without looking at them at all**. That needs some structure in the catalog, and the catalog already has some: categories.
