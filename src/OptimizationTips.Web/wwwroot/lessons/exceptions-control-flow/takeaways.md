## Takeaways

- **Exceptions are for the exceptional.** Throwing one allocates an object, captures a stack trace, searches for a handler and unwinds the stack: microseconds each, versus nanoseconds for an `if`. That's fine when it happens once; it's not fine when it happens on every third line of a file. Wrapping and rethrowing doubles the cost, and logging an exception adds the price of turning its stack trace into text.
- **If failure is a normal outcome, return it instead of throwing it.** `int.TryParse`, `Dictionary.TryGetValue`, `Enum.TryParse` and friends report failure with a `bool`. Write your own `bool TryXxx(..., out result)` methods for the same reason.
- **Check, don't catch.** `parts.Length < 3` is cheaper and clearer than catching `IndexOutOfRangeException`, which usually signals a bug rather than bad data.
- **`Split` and `Substring` allocate.** Each call creates new strings. `ReadOnlySpan<char>` lets you slice and parse a line in place, with no allocations at all.
- **Pass a culture when parsing machine data.** `CultureInfo.InvariantCulture` makes `"1.5"` and `"1,200"` mean the same thing on every server.

### When *not* to bother

Exceptions are still the right tool for things that *shouldn't* happen: a missing configuration file, a lost database connection, a bug that leaves an argument `null`. Replacing those with error codes just makes failures easier to ignore. And if bad input is genuinely rare (one malformed line in a million), a `try`/`catch` around `int.Parse` costs nothing noticeable. Spans are worth it for high-volume parsing; for a form with three fields, `TryParse` on ordinary strings is plenty. For real CSV, with quoted fields and embedded commas, use a CSV library rather than `Split`.
