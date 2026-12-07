### The original: a string that grows by copying itself

This reads like a single pass over the customers: build a row, add it to the file. The catch is the `+=`.

A .NET `string` is **immutable**: once created, it can never change. So `csv += row` cannot "add to the end" of `csv`. It does this instead:

```csharp
string newCsv = new string(csv.Length + row.Length); // allocate a bigger string
copy(csv, into: newCsv);                             // copy *everything written so far*
copy(row, into: newCsv);                             // then the new row
csv = newCsv;                                        // the old string is now garbage
```

The first row copies about 80 characters, the second about 160, the thousandth about 80,000. The work adds up like 1 + 2 + 3 + … + n, which is about n² / 2.

| Rows | Final file size | Characters copied in total |
|---|---|---|
| 1,000 | ~80,000 | ~40 million |
| 4,000 (default) | ~320,000 | ~640 million |
| 8,000 | ~640,000 | ~2.6 billion |

That's the signature of **O(n²)**: double the rows and the time roughly quadruples. Try it by switching to the largest size.

### It's also hard on memory

Every iteration leaves the previous version of the file behind as garbage, so the garbage collector has to clean up more than a gigabyte to produce a 640 KB result. Once a string passes about 85 KB, .NET allocates it on the *Large Object Heap*, which is only cleaned up by the most expensive kind of collection.

> **Spot it in code review:** `+=` (or `x = x + ...`) on a `string` inside a loop, especially when the loop runs over data that can grow, like rows, records or lines of a file.

Press **Run** to see the timing, then move on to level 2.
