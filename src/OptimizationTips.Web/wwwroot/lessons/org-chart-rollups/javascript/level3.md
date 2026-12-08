### Remember every team total (memoization)

The CEO's total needs the CFO's total, which needs the head of accounting's. Then the outer loop asks for the CFO's total *directly*, and level 2 computes it from scratch again. The answer never changes, so compute it once and **remember** it in a `Map`:

- **Already there?** Return it: one lookup, however big the team is.
- **Not yet?** Compute it from the reports (whose totals get cached on the way) and store it.

Every team is now summed exactly once. Each employee gets one call from the outer `map` and one from their manager, and only the first does any work: about **3,000 calls** instead of ~11,000. That's **O(n)**, and the general idea behind dynamic programming: when a recursive function keeps being asked the same question, store the answer.

### What it still costs

- **Two `Map` lookups per call** (the memo and the reports index), plus one result object per team.
- **Recursion.** The call stack is as deep as the org chart. Ten levels is nothing, but a tree from bad data, or a different kind of tree like a comment thread, can be thousands of levels deep, and then the engine throws `RangeError: Maximum call stack size exceeded`.
