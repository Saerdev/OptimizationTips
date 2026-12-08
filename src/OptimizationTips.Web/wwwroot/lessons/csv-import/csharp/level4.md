### Read every character once

Level 3 still cuts the text up before it looks at it. For each row it calls `IndexOf('\n')` to find the end of the line, then `IndexOf(',')` five times to find the fields, and only *then* reads the characters again to parse them. `IndexOf` is very fast on long text, but every call has a fixed cost to set up, and our fields are 3 to 8 characters long. Most of the work is the setup.

So this level drops the slicing and walks the text with a single position, `p`, that only ever moves forward:

1. **Skip two fields** by stepping over characters until two commas have gone by (stopping with an error if a `\n` comes first).
2. **Currency:** read three letters and check that a comma follows: `text[p + 3] == ','`.
3. **Amount:** read digits while there are digits, then expect `.`, two digits and a comma.
4. **Status:** almost every row is `settled\n`. If the next 8 characters are exactly that, add the amount, and we already know the next line starts right after them. Otherwise, step to the next `\n`.

There's no separate "find the line" step: the parser *is* the line finder. Each character of the export is read once, with a comparison or a multiply-add, and the loop makes no method calls except `StartsWith` on 8 characters.

| | Per row |
|---|---|
| Level 3 | 6 `IndexOf` calls, then read the fields again to parse them |
| Level 4 | one pass over ~34 characters, no searching |

Same totals as level 1, a small fraction of the time and no garbage. Press **Benchmark** to compare all four.

### Know when this trick is wrong

This is the least readable version, and the one that's easiest to break. The checks for "past the end of the line" are scattered through the code instead of being handled once by `NextLine`, so a change to the format (a new column, quoted fields, `\r\n` line endings from a Windows export) means re-reading every line of it. Keep a test suite of bad rows next to it.

And for real-world CSV, with quotes, escaped commas, and embedded newlines, don't write your own at all: use a library such as **Sep** or **CsvHelper**, or `TextFieldParser`. The fastest ones use exactly these tricks (spans, no per-field strings, SIMD) and have already been tested against the weird files you haven't seen yet.
