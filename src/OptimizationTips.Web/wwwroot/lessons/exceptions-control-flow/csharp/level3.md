### Slice the line in place with spans

A `ReadOnlySpan<char>` is a lightweight *view* of a range of characters inside an existing string: a reference to where it starts plus a length. Slicing a span with `line[..comma]` creates a new view, but copies no characters and allocates nothing.

So instead of splitting the line into new strings, `TryReadRow` finds the commas and narrows the view:

```csharp
int comma = line.IndexOf(',');          // find the end of the first field
ReadOnlySpan<char> idField = line[..comma];
ReadOnlySpan<char> rest = line[(comma + 1)..];
```

`int.TryParse` has an overload that accepts a `ReadOnlySpan<char>`, so the fields are parsed right where they sit in the original string.

| | Allocations per line | Characters copied per line |
|---|---|---|
| Level 2 (`Split`) | 1 array + 3 strings | the whole line |
| Level 3 (spans) | **none** | none |

With no allocations, the garbage collector has nothing to do, and `IndexOf` on a span is vectorized, checking many characters per CPU instruction.

### Your own Try method

The parsing moved into `TryReadRow`, which follows the same pattern as `int.TryParse`: return `true` with the results in `out` parameters, or `false` for bad input. It keeps the loop readable and puts the rules for a valid line in one place.

Note the third `IndexOf`: `Split` gave us `parts[2]` even when a line had extra columns, so the span version stops the quantity field at the next comma too. When you rewrite parsing code, keep its behavior on bad input *identical*, not just on good input.

Expect roughly another 1.5–2× over level 2; press **Benchmark** to see it on your machine. Big-O is still O(n).

> Spans can't be stored in fields of a class or used across `await`. They're for short-lived, in-the-moment work like parsing one line, which is exactly what they're good at.
