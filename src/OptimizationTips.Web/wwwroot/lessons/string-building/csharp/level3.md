### Append each piece straight into the builder

Two changes remove the remaining waste.

**1. No temporary row string.** `Append` returns the builder itself, so calls can be chained. Each field is copied directly into the builder's buffer, and the separators are appended as single `char`s:

```csharp
sb.Append(c.CustomerNumber).Append(',')
  .Append(c.Name).Append(',')
  .Append(c.Email).Append('\n');
```

If you prefer interpolation, `StringBuilder` (since .NET 6) has an `Append` overload that takes an interpolated string *handler*. `sb.Append($"{c.Name},{c.Email}\n")` looks like it builds a string, but the compiler turns it into the same series of appends, with no temporary string. Numbers and dates in the holes are formatted in place too, which matters once your rows contain them. Pass a culture for those, as in `sb.Append(CultureInfo.InvariantCulture, $"...")`, so a server set to German doesn't write `12,50` into a CSV file.

**2. A capacity up front.** `new StringBuilder(64 + customers.Count * 100)` reserves room for the whole file in one allocation, based on an estimate of about 80 characters per row plus some slack. Without it, the builder starts at 16 characters and keeps adding chunks as it grows. An estimate that's a bit off is fine: too small and it grows as usual, too big and a little memory goes unused.

| | Allocations per row | Times each character is copied |
|---|---|---|
| Level 2 | a row string + an array of pieces | 3 (row, builder, `ToString`) |
| Level 3 | none | 2 (builder, `ToString`) |

Big-O is unchanged, O(n). This level trims the constant factor; press **Benchmark** to compare on your machine.

> For really large exports, skip the in-memory string entirely and write each row to a `StreamWriter` over the HTTP response or file. Memory use then stays flat no matter how many customers there are.
