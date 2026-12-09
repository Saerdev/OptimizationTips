### Optimize what looks slow: the regex and string.Format

Suppose nobody looked at the stopwatch, and someone went with the two popular theories: "regexes are slow" and "`string.Format` allocates like crazy". They fix both.

The parser is rewritten with spans. Instead of splitting the export into 13,000 row strings and running a pattern over each, it walks the text once, slices each field in place with `IndexOf`, and reads the date's digits directly:

```csharp
string invoice = NextField(ref row, ',').ToString();
string customerCode = NextField(ref row, ',').ToString();
DateTime date = ParseDate(NextField(ref row, ','));
```

And each report line is appended to one `StringBuilder` as an **interpolated string**, instead of a `string.Format` per line and a `Join` at the end:

```csharp
text.Append(CultureInfo.InvariantCulture,
    $"{order.Invoice,-18}{order.Date:yyyy-MM-dd}  {customer.Name,-30}...{net,12:N2}");
```

This looks like it builds a string first, but it doesn't. The C# compiler turns an interpolated string passed to `StringBuilder.Append` into a series of calls that format each value directly into the builder: no `object[]` for the nine arguments, no boxed copy of every number, no format string to parse at run time, no per-line string, and no `Join` copying all the lines again. The alignment (`,-18`) and format (`:N2`) work exactly as in `string.Format`, so the report is identical, character for character.

Both are good rewrites. The parse stage goes from about **20 ms to about 1 ms**, more than 15× faster, and formatting gets about a third faster. In a code review they'd both get a thumbs-up.

And the report?

| Stage | Level 1 | Level 2 |
|---|---|---|
| Parse | ≈ 20 ms | ≈ 1 ms |
| Match | ≈ 72 ms | ≈ 72 ms |
| Format | ≈ 7 ms | ≈ 4.5 ms |
| **Whole job (median)** | **≈ 96 ms** | **≈ 73 ms** |

About **1.3× faster**. One stage got 15× faster and another 1.5×; the job got 1.3× faster, because those two stages were only a quarter of it to begin with. Even an *infinitely* fast parser and formatter couldn't beat about 1.4× here: the other 73% of the time is still there.

That's the rule worth remembering from this lesson (it has a name, *Amdahl's law*): **the speedup of the whole is limited by the share of the part you improved.** Make a 5% stage free and you've saved 5%.

### Was it wasted?

Not entirely. Both rewrites allocate far less and will matter later, once the real problem is gone. But they were the wrong *first* move: an afternoon of work for a 25% gain, while a five-line fix for a 10× gain sat in the stage between them. The parser rewrite also cost something: the regex documented the exact format of a valid row in one line, and that check is now spread over a few `Parse` calls that only catch broken numbers and missing fields.

Run both levels and compare the console output. The match line didn't move.
