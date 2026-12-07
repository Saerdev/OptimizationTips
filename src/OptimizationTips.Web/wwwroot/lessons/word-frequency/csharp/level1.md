### The original: count each distinct word by rescanning all of them

Every line here is reasonable on its own: lowercase, split, collect the distinct words, count each, sort, take 10. The problem is how two of those steps are done.

- **`uniqueWords.Contains(word)`** is a linear search of a `List<string>`. Every time a word turns up that hasn't been seen before, it compares it against *every* distinct word found so far.
- **`words.Count(w => w == u)`** walks the *entire* array of words, once for every distinct word. Written out, it's a loop inside a loop:

```csharp
foreach (var u in uniqueWords)          // u times (distinct words)...
{
    int n = 0;
    foreach (var w in words)            // ...n times each (all words)
        if (w == u) n++;
}
```

At the default size (500 reviews) the text has about **7,800 words** and **1,300 distinct** ones. The counting step alone is 1,300 × 7,800 ≈ **10 million** delegate calls and string comparisons, to produce 1,300 numbers. `Contains` adds a few million more.

### Why it gets worse so fast

The cost is *words × distinct words*. More reviews means more words **and** more distinct words (rare product names, typos), so tripling the reviews makes it far more than three times slower. Try the 1,500 size.

### A quieter issue: culture

`ThenBy(wc => wc.Word)` uses the default string comparer, which is **culture-sensitive**: the order depends on the machine's language settings, and it's slower than a plain character comparison. `ToLower()` is culture-sensitive too (in Turkish, `"I".ToLower()` is `"ı"`, not `"i"`). Here both happen to give the expected result, because the words are plain a–z and the sandbox runs with the invariant culture, but levels 2 and 3 say what they mean.

> **Spot it in code review:** `Contains` on a `List` to build a distinct list, or `Count(...)`, `Where(...).Count()` or `FindAll` inside a loop over the same data. `Distinct()` + `Count(predicate)` is the LINQ version of the same trap.

Press **Run** to see the timing, then move on to level 2.
