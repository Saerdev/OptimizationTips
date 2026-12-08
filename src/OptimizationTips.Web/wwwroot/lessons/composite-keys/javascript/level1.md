### The original: a brand-new string for every sale

We need a `Map` keyed by **two** IDs, and a `Map` key is a single value. The quickest fix is to glue the IDs into a string: `` `${sale.storeId}-${sale.productId}` ``, giving keys like `"7-112"`. (The dash matters: without it, store 1 / product 23 and store 12 / product 3 would both be `"123"`.)

### Why not just use an array as the key?

It's the first thing people try, and it silently doesn't work:

```js
map.set([7, 112], 3);
map.get([7, 112]);   // undefined!
```

`Map` compares object keys by **identity**, not by contents. Two arrays with the same numbers are still two different objects. JavaScript has no value-type tuples (unlike C#'s `(int, int)`), so there's no built-in way to say "these two numbers together are the key". That's exactly why string keys are so common in JavaScript.

### What the string costs

For every sale:

1. **Converting both numbers to text** and building a new string from three pieces.
2. **An allocation** on the heap: at the default size, 500,000 short-lived strings for the garbage collector, to describe only 10,000 distinct pairs.
3. **Hashing.** A brand-new string has no cached hash, so `get` has to read every character to compute it, then compare the characters with the key stored in the `Map`. `set` finds the same entry again.

None of that is visible in big-O: the loop is O(n) either way. It's pure constant factor, and in the hottest loop of the service it's most of the work.

> **Spot it in code review:** template strings, `+` or `.join()` used to build `Map`/`Set`/object keys inside a loop. The same applies to plain objects used as dictionaries (`totals[key] = ...`), where every key is a string anyway.

Press **Run** to see the timing, then move on to level 2.
