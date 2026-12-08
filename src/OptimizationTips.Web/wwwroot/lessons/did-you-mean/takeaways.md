## Takeaways

- **Answer the question you're asking.** "Is this within 2 edits?" is much cheaper than "what's the exact distance?". A bounded algorithm can stop as soon as the answer is clearly no, and in a search almost every answer is no.
- **Allocation in the innermost loop adds up.** One small matrix per pair meant hundreds of thousands of throwaway tables per batch. A DP table only needs the previous row: two arrays, allocated once, reused for every pair.
- **Banded DP with a cut-off turns O(a × b) into O(k × a).** Cells more than k from the diagonal can't be within k, and once a whole row is over the limit, the final answer is too (Ukkonen's cut-off).
- **Tighten the bound as you learn more.** The best distance so far is the new limit, so every good match makes the rest of the search cheaper. Keep the limit *equal* to the best when ties still matter.
- **Cheap lower bounds before expensive checks.** Length difference and the letter-set mask both prove "too far" in one or two instructions, and they're never wrong, only sometimes inconclusive. Order filters from cheapest to most expensive.
- **Search the likely candidates first.** Visiting same-length terms first finds a good match early, which shrinks the limit for everything after it.
- **Make tie-breaks explicit and culture-free.** "Closest, then alphabetical" needs an ordinal comparison (`string.CompareOrdinal`, or `<` on JavaScript strings), or different machines can suggest different terms.

### When to use an index instead

All four levels still loop over the whole catalog for every query. Level 4 makes that loop very cheap, which is plenty for tens of thousands of terms. For millions of terms, or a high query rate, build an index once: a **BK-tree** (prunes by the triangle inequality), **SymSpell** (precomputed deletions in a hash table, fastest lookups, biggest index), or a **trigram index** (the approach behind `pg_trgm` and most search engines). If the search engine you already use has fuzzy matching built in, use that before writing any of this.
