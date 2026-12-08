### One pass with spans, and no full sort

Level 2 is linear, but look at what it allocates before counting anything: `ToLower()` makes a lowercase **copy of the whole text**, and `Split` makes a **new string for every word** (about 7,800 of them) plus an array to hold them. Almost all of those strings are duplicates of words already in the dictionary, garbage the moment they're counted.

This version walks the original text once, word by word, without copying it:

- **`rest.IndexOfAny(Separators)`** finds the end of the next word. `Separators` is a `SearchValues<char>`, built once, which lets the search check many characters at a time with SIMD instructions instead of testing them one by one.
- The word is a `ReadOnlySpan<char>`: a view into the original text, not a new string.
- **`word.ToLowerInvariant(lower)`** lowercases it into a small `stackalloc` buffer. Stack memory costs nothing to allocate or free.
- **`counts.GetAlternateLookup<ReadOnlySpan<char>>()`** (.NET 9+) lets the dictionary look up a span directly. It works because `StringComparer.Ordinal` knows how to hash and compare a span exactly as it would the equivalent string.
- **`CollectionsMarshal.GetValueRefOrAddDefault`** on that lookup does find-or-add in one hash lookup and returns a `ref` to the count. Only when the word is new does the dictionary create a string for the key: about 1,300 strings instead of 7,800.

### Top 10 without sorting 1,300 entries

Sorting everything costs O(u log u) comparisons, but we only want 10 results. So the code keeps a list of the 10 best so far. Most words lose to the current 10th place on the **first** comparison and are skipped; only a handful ever get inserted. That's one pass over the dictionary.

### Trade-offs

- It's longer and less obvious than level 2, for a smaller win than level 1 → 2. That's typical: the first fix is the big one.
- `ToLowerInvariant` is used deliberately: culture-specific lowercasing has no place in counting keys.
- `SearchValues` only pays off when it's created once and reused; building it per call would cost more than it saves.
- Spans can't be stored in fields or used across `await`; this kind of code belongs in a small, well-tested helper.
