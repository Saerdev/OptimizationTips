### One pass over the characters, and no full sort

Level 2 is linear, but look at what it allocates before counting anything: `ToLower()` makes a lowercase **copy of the whole text**, and `Split` makes a **new string for every word** (about 7,800 of them) plus an array to hold them. Almost all of those strings are duplicates of words already in the dictionary, garbage the moment they're counted.

This version walks the original text once, character by character:

- Each letter is lowercased into a small `stackalloc` buffer. Stack memory costs nothing to allocate or free.
- At a separator, the buffer holds one complete word as a `Span<char>`, which is a view of memory, not a string.
- **`counts.GetAlternateLookup<ReadOnlySpan<char>>()`** (.NET 9+) lets the dictionary look up a span directly. It works because `StringComparer.Ordinal` knows how to hash and compare a span exactly as it would the equivalent string.
- **`CollectionsMarshal.GetValueRefOrAddDefault`** on that lookup does find-or-add in one hash lookup and returns a `ref` to the count. Only when the word is new does the dictionary create a string for the key: about 1,300 strings instead of 7,800.

### Top 10 without sorting 1,300 entries

Sorting everything costs O(u log u) comparisons, but we only want 10 results. So the code keeps a list of the 10 best so far. Most words lose to the current 10th place on the **first** comparison and are skipped; only a handful ever get inserted. That's one pass over the dictionary.

### Trade-offs

- It's longer and less obvious than level 2, for a smaller win than level 1 → 2. That's typical: the first fix is the big one.
- The separators are hard-coded in the `if` instead of an array, and `ToLowerInvariant` is used deliberately: culture-specific lowercasing has no place in counting keys.
- Spans can't be stored in fields or used across `await`; this kind of code belongs in a small, well-tested helper.
