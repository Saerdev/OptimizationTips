### Build the "reports" index once

Each row points *up* to its manager, but the question walks *down*. So flip the tree once before recursing: `Map.groupBy` (available in every current browser and Node 21+) makes one pass and files each employee under their `managerId`. Inside `sumTeam`, `reportsOf.get(managerId)` is a hash lookup that returns exactly that manager's direct reports. People with no reports aren't in the map at all, hence the `?? []`.

| | Work at 1,500 employees |
|---|---|
| Level 1 | ~11,000 calls × 1,500 callbacks ≈ **16,000,000** callback calls |
| Level 2 | 1,500 (group) + ~11,000 lookups ≈ **12,500** steps |

That removes the n² part: each call now costs only as much as its own direct reports.

### What's still wasted

Each team is still added up once for every manager above it, so there are still ~11,000 calls, each returning a fresh `{ headcount, salary }` object: **O(n × depth)**. For a typical org chart that's fine, because depth grows slowly, but it's still repeated work.

> This index is the change that matters most. For a small org chart you could stop here.
