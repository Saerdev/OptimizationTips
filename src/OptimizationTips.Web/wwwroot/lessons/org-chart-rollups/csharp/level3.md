### Remember every team total (memoization)

Look at the calls level 2 makes. The CEO's total needs the CFO's total, which needs the head of accounting's total. Then the loop asks for the CFO's total *directly*, and it's recomputed from scratch. The answer never changes, so compute it once and **remember** it.

`teamTotals` is a `Dictionary<int, (int, long)>`. The first thing `SumTeam` does is check it:

- **Already there?** Return it. That's one hash lookup, however big the team is.
- **Not yet?** Compute it from the reports (whose totals get cached on the way) and store it before returning.

Every team is now summed exactly once. Each employee gets one call from the outer loop, one from their manager, and only the first one does any work: about **3,000 calls** instead of 11,177, and each person's salary is added once per *direct* manager rather than once per ancestor. That's **O(n)**.

This is the general trick behind dynamic programming: when a recursive function is asked the same question over and over, store the answer the first time.

### What it still costs

- **Hashing.** Every call does a dictionary lookup, and every team does an insert. Lookups in the `ILookup` hash too. That's cheap, but it's most of what's left.
- **Recursion.** The call stack is as deep as the org chart. Ten levels is nothing, but a parent-pointer tree from bad data (or a different kind of tree, like a comment thread or a folder hierarchy) can be thousands of levels deep, and a `StackOverflowException` can't be caught: it kills the process.
