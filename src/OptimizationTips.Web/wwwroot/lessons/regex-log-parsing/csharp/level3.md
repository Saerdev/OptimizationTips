### No regex, no parsing, no allocations

Our format is simple and fixed, so we can read it directly with `ReadOnlySpan<char>`, a window onto the original string that never copies it.

**1. Reject with a few character comparisons.** Find the first space; a timestamp is always 24 characters, so anything else (stack traces) is out. Then `rest.StartsWith("ERROR [")` throws away the 95% of lines that aren't errors after comparing a handful of characters.

**2. Compare timestamps as text.** ISO-8601 puts the biggest unit first (`yyyy-MM-ddTHH:mm:ss.fffZ`), with fixed widths and zero padding, so for timestamps in the same format and the same zone, **text order is time order**. We format the window bounds into that format *once*, then each line's timestamp is checked with `SequenceCompareTo`, an ordinal character comparison. No parsing at all.

**3. Look up the service name without creating a string.**

```csharp
var countsBySpan = counts.GetAlternateLookup<ReadOnlySpan<char>>();
CollectionsMarshal.GetValueRefOrAddDefault(countsBySpan, serviceSpan, out _)++;
```

An *alternate lookup* (.NET 9+) lets a `Dictionary<string, int>` be searched with a span: it hashes and compares the characters directly. A string is only allocated the first time a new service name is added: **8 strings** for the whole run instead of one or more per line.

### The result

Per line, the common case is now one `IndexOf` and one short `StartsWith`. No regex engine, no `DateTimeOffset`, no garbage. It's still O(n), but with a tiny constant. Press **Benchmark** to compare all three.

### The trade-offs

This code **trusts the format**. Comparing timestamps as text only works if every line uses exactly the same layout and the same zone (`Z`); a line written as `+01:00` would be compared wrongly without any error. The regex in level 2 documents the format and is easier to change. Choose this level for hot paths you've measured, and cover it with tests that include the odd lines.
