### Keep it sorted instead of re-sorting

The list is already in order before each new score arrives. So instead of sorting it again, find where the new score belongs and put it there:

```csharp
int index = sorted.BinarySearch(points);   // ~11 comparisons for 2,000 items
if (index < 0) index = ~index;             // "not found" encodes the insert position
sorted.Insert(index, points);              // shift the rest one slot to the right
```

`BinarySearch` halves the range each step, so it needs about log₂(n) comparisons. When the value isn't in the list it returns a negative number: the bitwise complement (`~`) of the position where it *would* go. That's the one gotcha with this API.

| | Work per arrival at 1,000 scores |
|---|---|
| Level 1 | sort: ~10,000 comparisons + a new list |
| Level 2 | ~10 comparisons + shift ~500 ints |

### Why it's still O(n²)

`Insert` has to move every element after the insert position one slot right. On average that's half the list, so the whole stream is still **O(n²)**. But moving a block of `int`s is a single `memmove` that the CPU does very quickly, which is why this level is dramatically faster even though its big-O only lost a log factor.

Two smaller wins come along: storing `int`s instead of `Score` references (we only ever need the points), and keeping the list ascending so new cutoffs are simply `sorted[Count - 10]`.

This is a good, general solution when you need the **whole** ranking. But re-read the ticket: we only ever look at 10th place.
