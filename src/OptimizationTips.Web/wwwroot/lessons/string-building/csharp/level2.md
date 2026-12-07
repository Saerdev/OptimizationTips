### Build into a buffer with StringBuilder

`StringBuilder` is the standard fix, and it's the one that matters. Instead of an immutable string, it keeps a **mutable buffer** of characters. `Append` copies the new text onto the end of that buffer and that's it: nothing already written gets touched again. When the buffer is full, it adds another chunk rather than copying everything into a bigger one. `ToString()` at the end copies the whole thing once into the final string.

| | Characters copied at 4,000 rows |
|---|---|
| Level 1 | ~640 million |
| Level 2 | ~320,000 (row strings) + ~320,000 (append) + ~320,000 (`ToString`) ≈ **1 million** |

That's **O(n²)** down to **O(n)**: hundreds of times less copying at the default size, and the gap keeps widening as the file grows.

### What's still wasteful

Look at what happens for each row:

```csharp
sb.Append(c.CustomerNumber + "," + c.Name + "," + c.Email + ... + "\n");
```

The `+` expression runs first. The compiler turns it into a single `string.Concat` call, which is efficient for what it does: it allocates a new ~80-character row string (plus an array to hold the 13 pieces) and copies every piece into it. Then `Append` copies that row into the builder, and the row becomes garbage. That's 8,000 short-lived allocations, and every character is copied one extra time. The same happens with other common patterns:

```csharp
sb.Append(string.Format("{0},{1}\n", a, b));   // format builds a temp string
sb.AppendLine(string.Join(",", fields));        // so does Join
```

None of these are wrong, and the big win is already in. But they're easy to tidy up, as level 3 shows.

> Why not `AppendLine`? It ends lines with `Environment.NewLine`, which is `\r\n` on Windows and `\n` on Linux. For a file format, pick the line ending yourself so the output doesn't depend on which server produced it.
