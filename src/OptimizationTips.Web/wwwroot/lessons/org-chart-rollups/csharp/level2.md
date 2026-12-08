### Build the "reports" index once

The tree is stored upside down for this question: each row points *up* to its manager, but we need to walk *down*. So before recursing, flip it once. `ToLookup(e => e.ManagerId)` makes a single pass and files every employee under their manager's ID. Inside `SumTeam`, `reportsOf[managerId]` is now a hash lookup that returns exactly that manager's direct reports, and an empty sequence for everyone else (no `ContainsKey` needed).

| | Work at 1,500 employees |
|---|---|
| Level 1 | 11,177 calls × 1,500-row scan ≈ **16,800,000** comparisons |
| Level 2 | 1,500 (build) + 11,177 lookups ≈ **12,700** steps |

That removes the n² part. The scan is gone, so each call now costs only as much as its own direct reports.

### What's still wasted

Problem 2 is untouched: `SumTeam` still walks each team once for every manager above it. The number of calls is still 11,177, which is **O(n × depth)**. For a typical org chart that's fine (depth grows slowly), but the head of a big division still has their whole subtree added up once for them, once for the VP above, once for the SVP above that, and so on.

> This index is the change that matters most. If the org chart is small, you could stop here.
