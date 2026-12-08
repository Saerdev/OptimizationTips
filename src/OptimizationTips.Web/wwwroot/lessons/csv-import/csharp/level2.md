### Slice the text instead of copying it

A `ReadOnlySpan<char>` is a **view** into memory someone else owns: a start and a length, nothing more. `rest.Slice(0, end)` doesn't copy any characters and doesn't allocate; it just describes a smaller window onto the same string. So we walk the export without ever cutting it into pieces:

```csharp
ReadOnlySpan<char> line = NextLine(ref rest);      // up to the next '\n'
ReadOnlySpan<char> currency = NextField(ref fields); // up to the next ','
```

`NextLine` and `NextField` find the next separator with `IndexOf` (which checks many characters at a time with SIMD instructions), return the window before it, and move `rest` past it. A span is a `ref struct`: it can only live on the stack, which is exactly why it's free, and why you can't store one in a field or a list.

Most of the APIs we need already accept spans:

- `decimal.Parse(ReadOnlySpan<char>, IFormatProvider)` parses the amount straight from the window. Still `decimal`, still `InvariantCulture`, same answer.
- `status.SequenceEqual("settled")` compares characters in place.
- `totals.GetAlternateLookup<ReadOnlySpan<char>>()` (.NET 9+) lets the `Dictionary<string, …>` be searched with a span. A string is only created the first time a currency is added: **8 strings** for the whole import.

### Total as you go

The other change: there's no `List<Payment>` anymore. Nobody needs the rows; finance needs the totals. Each row updates its currency's running total through `CollectionsMarshal.GetValueRefOrAddDefault`, one hash lookup, and is forgotten. We also stop parsing the order and customer IDs, since nothing uses them.

| | Per row |
|---|---|
| Level 1 | 1 line string, 1 array, 5 field strings, 1 `Payment` (~8 allocations, kept until the end) |
| Level 2 | a few spans on the stack: **no allocations** |

The memory graph is now flat: at the default size the import allocates about 2 KB in total (the dictionary, the 8 currency strings and the result) and the GC never runs. Press **Run** to see what that's worth.

### What's left

Most of the remaining time goes to two things: `decimal.Parse`, which is a general-purpose parser for every number format .NET supports, and the dictionary, which hashes the currency code for every settled row. Level 3 replaces both.
