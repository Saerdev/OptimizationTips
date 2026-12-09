## Takeaways

- **Count the distinct questions.** Before optimizing an expensive function, compare the number of calls with the number of different argument combinations. 50,000 calls for 652 questions is a cache waiting to happen.
- **Memoize only pure calls.** Same arguments, same answer, no side effects anyone depends on, for as long as the cache lives.
- **Tie the cache's lifetime to its data.** A cache that lives as long as one rate card can never serve a stale price. A `static` cache needs explicit invalidation when the source changes, and a size limit.
- **Formatted strings are expensive keys.** Each lookup builds, hashes and compares a new string. Use a tuple or a record struct for composite keys.
- **A small, dense key space is an array.** When every part of the key is a small integer, pack them into one index and the cache becomes a single array read.
- **Guard packed keys.** Check every part's range, and derive the multipliers from the owner's constants, so a new zone can't silently collide with an old one.

### When *not* to bother

If the function is cheap, or almost every call asks something new, a cache only adds memory and a lookup. If it's called a few hundred times per request, a `Dictionary` with a tuple key is plenty and reads naturally; the packed array is for hot loops over a key space you know is small and fixed. And if the function is yours to change, consider making it cheaper first: here, parsing the rate card once into a table would help every caller, cached or not.
