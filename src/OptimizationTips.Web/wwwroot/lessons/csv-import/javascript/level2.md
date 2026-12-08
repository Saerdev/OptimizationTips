### Find the separators instead of splitting

We don't need the text in pieces; we need to know **where** the pieces are. `indexOf` takes a start position, so we can find each separator in the big string directly:

```js
let lineEnd = csv.indexOf('\n', lineStart);
const c1 = csv.indexOf(',', lineStart);   // after orderId
const c2 = csv.indexOf(',', c1 + 1);      // after customerId
const c3 = csv.indexOf(',', c2 + 1);      // after currency
const c4 = csv.indexOf(',', c3 + 1);      // after amount
```

Those are just numbers. No line string, no field array, no strings for the IDs we never use. We only take out the pieces we actually need:

- The **amount**, with `csv.slice(c3 + 1, c4)` for `parseFloat`, still converted to whole cents the same way.
- The **status** isn't taken out at all: `csv.startsWith('settled', c4 + 1)` compares the characters where they stand, and the length check makes sure it isn't `settledX`.
- The **currency**, with `slice`, but only for settled rows, to look up its running total.

### Total as you go

There's no `payments` array anymore. Nobody needs the rows; finance needs the totals. Each settled row adds to its currency's entry in a `Map` and is forgotten. That also means nothing survives from one row to the next, so the little garbage that's left (a short amount string per row, a currency string per settled row) dies young and is the cheapest kind for the GC to clean up.

| | Per row |
|---|---|
| Level 1 | 1 line string, 7 arrays, 5 field strings, a row object and a payment object (~16 allocations, kept until the end) |
| Level 2 | 5 `indexOf` calls, 1–2 short strings that die immediately |

### What's left

`parseFloat` still has to handle every number format JavaScript knows (signs, exponents, `Infinity`), and every settled row still builds a currency string just to hash it in the `Map`. Level 3 replaces both with plain character arithmetic.
