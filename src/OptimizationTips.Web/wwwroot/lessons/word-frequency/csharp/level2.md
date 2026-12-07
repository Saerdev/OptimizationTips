### Count in a Dictionary

The fix is to count while you go. A `Dictionary<string, int>` maps each word to its count, so each word costs **one hash lookup** instead of a scan:

```csharp
counts.TryGetValue(word, out int n); // n is 0 if the word is new
counts[word] = n + 1;
```

There's no separate "distinct words" step any more: the dictionary's keys *are* the distinct words.

| | At 500 reviews (~7,800 words, ~1,300 distinct) |
|---|---|
| Level 1 | ~1,300 × 7,800 ≈ **10 million** comparisons, plus `Contains` |
| Level 2 | ~7,800 lookups + sorting 1,300 entries |

That's **O(n × u) → O(n + u log u)**: one pass over the words, then a sort of the distinct ones. Triple the reviews and it takes about three times as long.

### Why `StringComparer.Ordinal`?

Two places compare strings: the dictionary (are these the same word?) and the tie-break (which word comes first?). Passing `StringComparer.Ordinal` to both means "compare the characters' numeric codes":

- It's the **fastest** comparison, with no culture rules to apply.
- It gives the **same answer on every machine**, whatever the server's language settings.
- For plain lowercase a–z words, ordinal order *is* alphabetical order, so the output matches level 1.

`new Dictionary<string, int>()` with no comparer is already ordinal, but saying so is clearer, and level 3's span lookups rely on it.

> This is the change that matters. In most production code you'd stop here.
