## Takeaways

- **"Distinct, then count each" is a nested loop.** `List.Contains`, `Count(predicate)`, `includes` and `filter(...).length` each walk a whole collection. Doing that once per distinct word costs words × distinct words.
- **Count with a hash table in one pass.** `Dictionary<string, int>` or `Map`: one lookup per word, and the counts are ready when the loop ends.
- **Big intermediate results cost time too.** Lowercasing the whole text and splitting it creates a second copy of the text plus one string per word. Scanning the characters yourself lets you create a string only for words you haven't seen before.
- **You rarely need to sort everything.** For the top 10 of a couple of thousand entries, keep a small list of leaders in one pass.
- **Compare strings ordinally when the answer has to be stable.** Ordinal (character-code) comparison is fast and gives the same order on every machine. Culture-aware comparison (`ThenBy(word)` with the default comparer, `localeCompare`) depends on the user's language settings, and is slower. Use it for text people read in a sorted list, not for tie-breaking or keys.

### When *not* to bother

Level 2 is what you want in almost all code: it's short, obviously correct, and linear. Go further only when a profiler says text processing is the bottleneck, for example a log or search indexer chewing through gigabytes. And if the reviews live in a database or a search engine, counting there (`GROUP BY`, a terms aggregation) beats pulling the text into your service at all.
