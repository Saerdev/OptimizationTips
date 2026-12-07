## Takeaways

- **Strings are immutable.** `s += x` never extends `s`; it allocates a new string and copies both parts into it. In a loop, that means copying everything built so far on every iteration: O(n²) characters copied for n rows.
- **Small tests hide it.** 50 rows copy a few hundred thousand characters, instantaneous. 50,000 rows copy tens of *billions*.
- **Use `StringBuilder` (or a `StringWriter`) to build text in a loop.** It appends into a growing buffer, so each character is copied about once.
- **Watch for temporary strings inside `Append`.** `sb.Append(a + "," + b)` or `sb.Append(string.Format(...))` builds a throwaway string first. Chain `Append` calls, or pass an interpolated string straight to `sb.Append($"...")`, which formats directly into the builder.
- **Give the builder a capacity when you can estimate the size.** It saves the builder from repeatedly allocating new chunks as it grows.
- **Format machine-readable output with the invariant culture**, so a server set to German doesn't write `12,50` into a CSV file.

### When *not* to bother

Joining a handful of pieces, like `firstName + " " + lastName` or a short log message, is perfectly fine: the compiler turns a single expression of `+` into one `string.Concat` call, and a `StringBuilder` would only add noise. The problem is specifically *repeated* concatenation onto a growing string. And for a file that can get really big, consider not building one string at all: write rows straight to the response or file stream with a `StreamWriter`, or use a CSV library that also handles quoting of commas and quotes inside values.
