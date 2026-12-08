### The original: rows as objects keyed by the header, then Map.groupBy

The code reads like a description of the file: split it into lines, split each line into fields, pair each field with its column name from the header (so the rest of the code can say `row.amount` instead of `values[3]`), turn that into a typed payment object, then keep the settled ones, group them by currency with `Map.groupBy` and add them up with `reduce`.

Keying rows by the header is a sensible habit, and it's what most "CSV to objects" helpers do: the import keeps working when someone adds or reorders a column.

### Money as floats: the bug this code avoids

JavaScript has one number type, a 64-bit binary floating-point `double`, and it can't store most decimal fractions exactly:

```js
0.1 + 0.2;            // 0.30000000000000004
```

Add up half a million amounts like that and the total drifts by a few cents, which is exactly what the finance team's reconciliation is supposed to catch. JavaScript has no built-in `decimal`, so this code does the next best thing: it converts each amount to **whole cents** straight away, `Math.round(parseFloat(amount) * 100)`, and only ever adds integers. Integers are exact in a `double` up to 2^53 (about 90 trillion euros in cents), so the totals are right. The rounding matters: `parseFloat("1.15") * 100` is `114.99999999999999`, not `115`.

### What all those splits cost

For every row, this code creates:

1. **A string for the line**, from `csv.split('\n')`.
2. **An array plus five strings** for the fields, from `line.split(',')`, including the two IDs we never use.
3. **Six more arrays and a row object**: `columns.map` builds five `[name, value]` pairs and an array to hold them, and `Object.fromEntries` turns them into an object. Objects built key by key like this often end up in V8's slower "dictionary mode" instead of getting a fixed shape.
4. **A payment object** with five properties, kept alive in the `payments` array until the end.

That's about **16 allocations per row**, nearly 10 million at the default size, and then `filter`, the `...lines` rest copy and `Map.groupBy` copy the references into new arrays a few more times. Most of these objects die young, which V8's garbage collector is good at, but "good at" still means stopping to scan and copy the survivors, and here a lot of them survive: the `lines` array and the `payments` array keep every row alive until the very end.

> **Spot it in code review:** `split`, `slice` or `substring` in a loop over a large input, especially when only some of the pieces are used. Every piece is a new string.

Press **Run** to see the timing, then move on to level 2.
