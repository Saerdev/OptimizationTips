### The original: build a regex, parse everything, then decide

Reading top to bottom, every line gets the full treatment:

1. **`new Regex(pattern)`**: parse the pattern text, build a syntax tree, optimize it, and generate the matcher's internal program. This is the expensive part, and it produces the exact same object 12,000 times.
2. **`Match`**: run that matcher over the whole line, including `(.*)$`, which captures a message we never use.
3. **`Groups[n].Value`** three times: three new strings per line.
4. **`DateTimeOffset.Parse`**: a general-purpose parser that has to figure out which of many date formats it's looking at.
5. Only *then* check whether the line is an ERROR, which 95% of them aren't.

So at the default size (12,000 lines) we construct 12,000 regexes, allocate about 35,000 strings and parse about 11,600 timestamps to count a few hundred errors. The work is O(n), linear in the number of lines, but the constant in front of that *n* is huge.

> **Spot it in code review:** `new Regex(...)` inside a loop or a frequently called method, and expensive parsing (`DateTime.Parse`, `JsonSerializer.Deserialize`, `Split`) done *before* the cheap check that discards most of the input.

### A correctness note

We use `DateTimeOffset.Parse` on purpose. `DateTime.Parse("...Z")` quietly converts the UTC timestamp into the **server's local time zone**, and comparing that to a UTC window gives the wrong answer on any machine that isn't set to UTC. Timestamps with time zones are a classic source of off-by-some-hours bugs.

Press **Run** to see the timing, then move on to level 2.
