### Count in a Map

Count while you go: a `Map` from word to count makes each word **one hash lookup** instead of a scan.

```js
counts.set(word, (counts.get(word) ?? 0) + 1);
```

The distinct-words step disappears, because the Map's keys *are* the distinct words.

| | At 1,000 reviews (~15,600 words, ~1,700 distinct) |
|---|---|
| Level 1 | ~1,700 × 15,600 ≈ **26 million** comparisons, plus `includes` |
| Level 2 | ~15,600 lookups + sorting 1,700 entries |

That's **O(n × u) → O(n + u log u)**: triple the reviews and it takes about three times as long, not ten.

### Why a `Map` and not a plain object?

`counts[word]` on a plain `{}` works until a review contains the word `constructor` or `__proto__`, which already exist on every object through its prototype. A `Map` has no inherited keys, keeps insertion order, and V8 optimizes it for frequent additions. (An object made with `Object.create(null)` avoids the prototype problem, but large dictionary-mode objects are no faster than a `Map`.)

### Why compare with `<` instead of `localeCompare`?

`<` on strings compares UTF-16 code units: the **ordinal** order. It's a simple native comparison, gives the same answer in every browser and locale, and for plain lowercase a–z words it *is* alphabetical order, so the output matches level 1.

> This is the change that matters. In most production code you'd stop here.
