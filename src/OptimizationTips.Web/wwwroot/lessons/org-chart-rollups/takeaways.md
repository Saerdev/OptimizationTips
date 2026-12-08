## Takeaways

- **A tree stored as parent pointers has no "children" until you build them.** Every "who reports to X?" against the flat list is a full scan. Build the children index once (`ToLookup`, `Map.groupBy`) before you walk the tree.
- **Recursion multiplies hidden costs.** A scan inside a recursive function runs once per *call*, and the number of calls is the size of the subtree. Do that for every node and the scan runs n × depth times.
- **If many callers ask the same question, remember the answer.** Each team total is needed by every manager above it. A `Dictionary` memo turns n × depth work into n.
- **Aggregates over a tree flow bottom-up.** Leaves are final immediately; a manager is final once all their reports have handed in. A queue plus a "reports still pending" counter gives you that order in O(n), with no recursion and no hashing.
- **Dense IDs are array indexes.** When IDs run from 1 to roughly n, they can index plain arrays, which beats any hash table.
- **Deep recursion is a reliability risk, not just a speed one.** A chain of a few thousand levels (bad data, or a different kind of tree, like comment threads or folder structures) can overflow the stack. The iterative pass can't.

### When *not* to bother

A 50-person org chart is fine with level 2; the index is the change that matters. If the data lives in SQL, a recursive CTE (`WITH RECURSIVE`) or a precomputed closure table may be the better place to roll it up. And if the tree changes rarely but is read constantly, compute the totals when it changes and store them, instead of on every page load.
