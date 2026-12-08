### Roll the totals up in one pass, bottom to top

Turn the problem around. Instead of each manager *asking* for their reports' totals (recursion), let each employee *hand* their finished total to their manager. Someone's total is finished when all of their direct reports have handed theirs in. People with no reports are finished from the start.

1. One pass over the list fills arrays indexed by employee ID: who your manager is, your own headcount (1) and salary, and `openReports`, how many direct reports you're still waiting for.
2. Put everyone with `openReports == 0` into the `ready` queue.
3. Take someone from the queue, add their totals into their manager's, and decrement the manager's `openReports`. When it hits 0, the manager is finished too, so they join the queue.

The queue empties at the CEO. Every employee is queued once and hands their total up once: about **3 array writes per person**, no hashing, no recursion, no closures, no `IEnumerable`.

| | Work at 1,500 employees |
|---|---|
| Level 1 | ≈ 16,800,000 comparisons + 11,177 closures and iterators |
| Level 2 | 11,177 recursive calls with hash lookups |
| Level 3 | ≈ 3,000 recursive calls with dictionary lookups |
| Level 4 | 1,500 queue steps over plain arrays |

The IDs are dense (1 to n), so `int[]` and `long[]` replace every dictionary. `CollectionsMarshal.AsSpan` walks the list without `List<T>`'s version checks.

### Why "no recursion" matters too

This version's stack use doesn't depend on the shape of the tree. A 10,000-level chain runs exactly like a bushy tree. And bad data fails safely: someone in a management cycle (A reports to B, B reports to A) never reaches `openReports == 0`, so their totals just never get passed up. The loop still ends, where the recursive versions would recurse until the stack overflows.

### Know when this trick is wrong

Arrays indexed by ID only make sense when IDs are small and dense. With GUIDs or sparse IDs, keep the same queue algorithm but use `Dictionary<TKey, int>` to map each ID to a position first. And for a small org chart, level 2 or 3 is easier to read and plenty fast.
