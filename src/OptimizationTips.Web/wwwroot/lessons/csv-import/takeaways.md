## Takeaways

- **`Split` copies.** Every piece becomes a new string (plus an array to hold them), including the pieces you never use. On a large input in a loop, that's most of your allocations.
- **Allocation is cheap, garbage collection is not.** Creating an object is a pointer bump; the cost arrives later, when the GC has to find what's still alive. Keeping every parsed row in a list makes each collection slower, because more objects survive.
- **Don't keep what you don't need.** If the result is a handful of totals, update the totals as you read each row. No list of records, no `GroupBy`.
- **Never parse or add money as a floating-point number.** `0.10` has no exact `double` representation, and the errors add up. Use `decimal`, or count integer **cents** in a `long` (or a JavaScript number, which is exact for whole numbers up to 2^53).
- **Spans are views, not copies.** `ReadOnlySpan<char>` plus `IndexOf` and `Slice` walks a big string without creating any new ones, and most parsing APIs (`int.Parse`, `decimal.Parse`, dictionary alternate lookups) accept spans directly.
- **A small, fixed key space is an array.** Three-letter codes, two-digit years, ASCII characters: turn the key into a number and index an array.
- **A hand-rolled parser owns all the validation.** Be strict, reject anything outside the format with a clear error, and test the bad rows on purpose.

### When *not* to bother

If the file is a few thousand rows, level 1 runs in milliseconds and is the easiest to read and change; keep it. Level 2 (spans and running totals, still using `decimal.Parse`) is the sweet spot for most code: much faster and still obviously correct. Keep the library parser whenever the input comes from people, may use another culture's number format, or may change shape, and use a real CSV library as soon as quotes or escaped commas appear. Save the hand-rolled parser for a format you control, in a job a profiler has pointed at.
