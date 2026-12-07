### Ask first: TryParse and a length check

`int.TryParse` does the same parsing as `int.Parse`, but reports failure by **returning `false`** instead of throwing. The parsed number comes back through an `out` parameter:

```csharp
if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int quantity))
    // use quantity
else
    // reject the line
```

It rejects exactly the same inputs: `"N/A"`, `""`, `"12.5"` and numbers too big for an `int` all return `false`. The missing-column case becomes an explicit check, `parts.Length < 3`, instead of a caught `IndexOutOfRangeException`.

| | Per bad line, at 20,000 lines (~6,600 bad) |
|---|---|
| Level 1 | two throws (each: allocate, capture stack trace, search for handler, unwind), then format both stack traces for the log |
| Level 2 | a method returns `false`, an `if` branches, and one short message is logged |

That's the change that matters: the time spent on bad lines drops from most of the run to almost nothing. Big-O stays O(n), but the constant factor shrinks dramatically. The code also reads better, because the rules for a valid line are written down in one `if` instead of being implied by which exceptions happen to be caught.

### What's left

Look at the first line of the loop:

```csharp
string[] parts = lines[i].Split(',');
```

For a three-column line, `Split` allocates an array and **three new strings**, copying every character of the line, even though we only need two of the fields and keep none of them. At 20,000 lines that's 80,000 allocations, all garbage the moment the iteration ends. Level 3 removes them.

> `TryParse` exists for most types that have a `Parse`: `decimal`, `double`, `DateTime`, `Guid`, `Enum`, `IPAddress` and more. If you find yourself catching `FormatException`, there's almost always a `TryParse` you could call instead.
