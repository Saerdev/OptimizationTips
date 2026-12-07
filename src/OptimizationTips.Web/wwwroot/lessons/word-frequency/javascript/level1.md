### The original: count each distinct word by rescanning all of them

Lowercase, split, collect the distinct words, count each, sort, take 10. Each line is idiomatic JavaScript, and two of them hide a loop over the whole data set:

- **`uniqueWords.includes(word)`** is a linear search. Each time a new word turns up, it's compared against every distinct word found so far.
- **`words.filter((w) => w === u).length`** walks the *entire* word array for every distinct word, and builds an array of all the matches just to read its `length`. For `"the"`, that's an array of over a thousand copies of the same word, thrown away immediately.

Written out, the counting step is a loop inside a loop:

```js
for (const u of uniqueWords) {      // u times (distinct words)...
  let n = 0;
  for (const w of words)            // ...n times each (all words)
    if (w === u) n++;
}
```

At the default size (1,000 reviews) the text has about **15,600 words** and **1,700 distinct** ones: 1,700 × 15,600 ≈ **26 million** callback calls and string comparisons, plus 1,700 temporary arrays for the garbage collector.

### Why it gets worse so fast

The cost is *words × distinct words*, and both grow as you add reviews (new product names, typos). Try the 2,500 size.

### A quieter issue: `localeCompare`

`a.word.localeCompare(b.word)` sorts by the rules of the user's language. That's right for a list people read, but it's much slower than comparing character codes, and the order can differ between browsers and locales. Here the words are plain a–z, so the result happens to be the same; levels 2 and 3 use ordinal comparison on purpose.

> **Spot it in code review:** `includes`/`indexOf` to build a distinct list, or `filter(...).length`, `find` or `reduce` over the whole array inside a loop or `map` callback over the same data.

Press **Run** to see the timing, then move on to level 2.
