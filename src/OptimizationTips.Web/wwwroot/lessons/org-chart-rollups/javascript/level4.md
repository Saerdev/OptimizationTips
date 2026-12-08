### Roll the totals up in one pass, bottom to top

Turn the problem around. Instead of each manager *asking* for their reports' totals (recursion), let each employee *hand* their finished total to their manager. A total is finished once all of that person's direct reports have handed theirs in; people with no reports are finished from the start.

1. One pass fills typed arrays indexed by employee id: manager, own headcount (1) and salary, and `openReports`, the number of direct reports still outstanding.
2. Everyone with `openReports === 0` goes into the `ready` queue.
3. Take someone from the queue, add their totals into their manager's, and decrement the manager's `openReports`. When it hits 0, the manager joins the queue.

The queue empties at the CEO. Each employee is queued once and hands up once: a few typed-array reads and writes per person, with no `Map`, no recursion, and no temporary objects until the final result.

| | Work at 1,500 employees |
|---|---|
| Level 1 | ≈ 16,000,000 callback calls + ~11,000 arrays |
| Level 2 | ≈ 11,000 recursive calls with `Map` lookups |
| Level 3 | ≈ 3,000 recursive calls with `Map` lookups |
| Level 4 | 1,500 queue steps over typed arrays |

Typed arrays are contiguous blocks of numbers that start at 0. `Float64Array` holds the payroll sums: they're whole dollars, and doubles are exact for integers up to 2⁵³, so the totals match the other levels exactly.

### Why "no recursion" matters too

Stack use no longer depends on the tree's shape, so a 10,000-level chain runs as well as a bushy tree. Bad data fails safely: people in a management cycle (A reports to B, B reports to A) never reach `openReports === 0`, so their totals just never get passed up, and the loop still ends.

### Know when this trick is wrong

Indexing arrays by id only works when ids are small and dense. With UUIDs or sparse ids, keep the same queue algorithm but map each id to a position with a `Map` first. For a small org chart, level 2 or 3 is easier to read and plenty fast.
