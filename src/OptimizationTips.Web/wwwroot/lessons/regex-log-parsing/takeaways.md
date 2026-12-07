## Takeaways

- **Build a `Regex` once.** `new Regex(...)` parses the pattern and builds a matcher every time. Keep it in a `static readonly` field. (The static `Regex.IsMatch(input, pattern)` helpers use a small cache, but an explicit field is clearer and never misses.)
- **Cheapest test first.** If 95% of the lines are going to be rejected, reject them with the cheapest check you have, before parsing anything.
- **Don't parse what you can compare.** Fixed-width ISO-8601 timestamps in the same time zone sort as text exactly as they sort as times. An ordinal string comparison answers "is it inside the window?" without creating a `DateTime`.
- **Every `.Value`, `Substring` and `Split` allocates a new string.** In a hot loop, work with `ReadOnlySpan<char>` slices of the original string, and use `GetAlternateLookup<ReadOnlySpan<char>>()` to look up dictionary keys from a span.
- **For more speed with regexes,** use `RegexOptions.Compiled` for a long-lived pattern, or the `[GeneratedRegex]` source generator, which also catches pattern mistakes at build time.

### When *not* to bother

For a config file, a few thousand lines, or a one-off script, level 2 is plenty: a static regex is readable and easy to change when the log format changes. Hand-written span parsing is more code, and it breaks silently when someone adds a field to the log line. Reach for it on hot paths you've measured. And if your logs are structured (JSON, or a log platform with indexed fields), query the fields instead of parsing text at all.
