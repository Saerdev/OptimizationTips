### The original: Split, Split again, decimal.Parse, then GroupBy

The code reads like a description of the file: split it into lines, split each line into fields, turn the fields into a `Payment`, then keep the settled ones, group them by currency and add them up. It even gets the hard part right: the amount is parsed as a `decimal` with `CultureInfo.InvariantCulture`, so `1234.50` means the same thing on a German server as on an American one.

### Why not `double`?

Because `double` can't store most decimal fractions exactly. `0.10` is really `0.1000000000000000055…`, and adding up a hundred thousand slightly-wrong numbers gives a total that's off by a few cents, which is exactly what reconciliation is supposed to catch. `decimal` stores base-10 digits, so `0.10` is exactly `0.10`. (The other safe option is to count in whole **cents** with a `long`; we'll get there in level 3.)

### What all those Splits cost

For every row, this code creates:

1. **A string for the line**, from `text.Split('\n')`.
2. **An array plus five strings** for the fields, from `line.Split(',')`. Each field is copied out of the line into its own new string, even the two we never use.
3. **A `Payment` object**, which lives in a list until the very end.

That's about **8 heap objects per row**. At the default size (150,000 rows) a single import allocates around **70 MB**, for a file that is only 10 MB of text, and even on a fast machine it triggers garbage collections, including a full (gen 2) one. Most of those objects die almost immediately, but the line array and the list of payments keep a lot of them alive until the end, so the GC can't just throw a whole generation away: it has to walk and copy the survivors.

Then LINQ adds its own layer: `Where` and `GroupBy` build a lookup holding a reference to every settled payment, before `Sum` finally does the arithmetic.

### Allocation is cheap; garbage is not

Allocating one object in .NET is very fast: bump a pointer. The cost shows up later, when the GC has to find out which objects are still alive. The more you allocate, the more often it runs, and the more you keep alive, the more work each run is. None of that appears in the code. It shows up in a profiler as "time in GC" and in the memory graph as a sawtooth.

> **Spot it in code review:** `Split` (or `Substring`, or `ToString`) inside a loop over a large input, especially when only some of the pieces are used. Every piece is a new string.

Press **Run** to see the timing, then move on to level 2.
