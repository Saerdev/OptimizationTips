## The ticket

> **SRCH-412:** Searching for "headphnoes" shows "No results". When a search finds nothing, suggest the closest catalog term: *"Did you mean headphones?"*

"Closest" means the **edit distance** (Levenshtein distance): the fewest single-letter insertions, deletions and replacements that turn the query into the term. "headphnoes" is two edits from "headphones". The rules from product:

- Suggest a term only if it's at most **2 edits** away. Anything further is a different word, not a typo.
- If several terms are equally close, pick the one that sorts first (ordinal, letter by letter), so the suggestion is the same on every server.
- If nothing is within 2 edits, show nothing.

The first version compares the query with every catalog term, keeps the close ones and takes the best. With the 500-term demo catalog it was instant. The catalog now has tens of thousands of search terms and keeps growing. Replaying 100 misspelled searches from the logs against it takes **several seconds**, far longer than the searches themselves, and every new product makes it slower. The same answers can come back in milliseconds.

Nothing in the code is wrong. The problem is how much of it runs for an answer that is almost always "no, this term is nowhere near".

### What you'll learn

- How the edit-distance table works, and why building a fresh one for every pair is so expensive
- Cheap checks that rule a term out before doing the expensive work
- Banded DP with an early exit: when you only care about distances up to k, the work per pair drops from O(a·b) to O(k·a)
- A one-instruction lower bound that rejects almost every term, and when to switch to a real index (BK-tree, SymSpell, trigrams) instead
