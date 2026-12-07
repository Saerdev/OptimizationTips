### Scan character codes, and no full sort

Level 2 is linear, but before it counts anything, `toLowerCase()` builds a lowercase **copy of the whole text**, and `split` with a regular expression runs the regex engine across it and builds an array of **15,600 new strings**, almost all duplicates of words already in the Map.

This version walks the original text once with `charCodeAt`, which returns a plain number. V8 compiles a loop like this into tight machine code: no regex engine, no intermediate array.

- At a separator, `text.slice(start, i)` creates the word. Only words containing a capital (`"Great"`, `"I"`) or a non-ASCII character get a `toLowerCase()` call; the rest are already lowercase.
- Each distinct word gets an integer **id**. A word seen before costs **one** `Map.get` plus an increment of `counts[id]`, instead of level 2's `get` *and* `set`.
- Treating `i === text.length` as one last separator means the final word is handled by the same code, with no copy-pasted block after the loop.

### Top 10 without sorting 1,700 entries

Sorting all of them costs O(u log u) comparator calls, but we only want 10. So the code keeps a small array of the 10 best so far. Most words lose to the current 10th place on the **first** comparison and are skipped. One pass, a handful of insertions.

### Trade-offs

- The separator test is hand-written. `/[\s,.!?]+/` also matches Unicode spaces such as a non-breaking space; this loop only knows the separators listed in it. Fine for this data, but it's the kind of detail that changes behavior.
- It's longer and harder to review than level 2, for a much smaller win than level 1 → 2. That's normal: the first fix is the big one. Reach for this only when profiling says the text processing matters.
