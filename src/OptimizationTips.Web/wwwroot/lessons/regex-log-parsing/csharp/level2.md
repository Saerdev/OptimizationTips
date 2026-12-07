### Build the regex once, and reject early

Two changes, both small.

**One `static readonly Regex`.** A `Regex` object is immutable and thread-safe, so a single instance can be shared by every call. The pattern is parsed and its matcher built **once**, when the class is first used, instead of 12,000 times. We also dropped `(.*)$` from the end: there's no point capturing a message we never read.

**Cheapest test first.** The level is checked before the timestamp is parsed. 95% of the lines are INFO, DEBUG or WARN, so they're now rejected without ever reaching `DateTimeOffset.Parse`. Using `Groups[2].ValueSpan` instead of `.Value` compares the level in place, without allocating a string for it.

| Per 12,000 lines | Level 1 | Level 2 |
|---|---|---|
| Regex constructions | 12,000 | 1 |
| Timestamp parses | ~11,600 | ~600 |
| Strings allocated | ~35,000 | ~300 |

### Faster regexes: `Compiled` and `[GeneratedRegex]`

By default .NET *interprets* the matcher program. Two options make matching itself faster:

- `RegexOptions.Compiled` turns the pattern into IL, which the JIT compiles to machine code. Construction gets much slower, matching much faster: worth it only for a long-lived static instance, like this one.
- The **`[GeneratedRegex]` source generator** writes the matcher as C# at build time: no startup cost, and you can read and debug the generated code. It's the recommended choice in modern .NET.

Neither helps here, though. This page's in-browser compiler doesn't run source generators, and the WebAssembly runtime can't compile IL at run time, so `Compiled` falls back to the interpreter. Natively they help a lot.

Even so, a regex is a general-purpose matching engine, and we're still allocating strings and parsing dates. Level 3 asks: do we need any of that?
