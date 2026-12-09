### The original: parse, match, format

`BuildReport` runs the three stages in order and wraps each one in a `Stopwatch`:

```csharp
var clock = Stopwatch.StartNew();
List<OrderLine> orders = ParseOrders(input.OrderExport);
double parseMs = clock.Elapsed.TotalMilliseconds;
clock.Restart();
```

That's all instrumentation is: start a clock, do the work, read the clock. At the end the job prints one line per stage, and you'll see them under **Console output** when you press **▶ Run**.

- **Parse** splits the export into rows and runs a regex over each row to pull out the six fields, then parses the date, quantity and price.
- **Match** calls `Customers.Find(...)` for every order line to get its customer.
- **Format** builds a fixed-width line per order with `string.Format`, then joins them.

### What the stopwatch says

One warm run natively at the default size (13,000 order lines, 1,625 customers):

| Stage | Time | Share |
|---|---|---|
| Parse | ≈ 20 ms | 20% |
| Match | ≈ 72 ms | 73% |
| Format | ≈ 7 ms | 7% |

The regex and `string.Format`, the two things the team suspected, add up to about a quarter of the time. The innocent-looking one-liner is the rest. `Find` doesn't *know* where a customer is: it walks the list from the start, comparing codes until one matches. That's about 800 comparisons for an average order line, and all 1,625 for the 117 lines whose account was closed:

| | At 13,000 lines |
|---|---|
| Customer comparisons in `Find` | ≈ 10.7 million |
| Regex matches in Parse | 13,000 |
| `string.Format` calls in Format | ≈ 12,900 |

Each comparison is cheap, but 10 million of anything is not. Your numbers will differ (the browser is far slower, and a garbage collection can land on any stage), but the *shape* won't: one stage dwarfs the other two.

### How to read the benchmark on this site

**▶ Run** compiles the level and calls it repeatedly at the chosen size. The result is the **median time per call**: the middle value of several samples, so one slow sample (a garbage collection, another tab doing work) doesn't skew it. The console output comes from the first call, which also pays for just-in-time compilation, so expect it to be a bit slower than the median.

**Benchmark all levels** runs every level at the same size and draws them as bars. Your code runs on .NET's WebAssembly interpreter, which is roughly 40–100× slower than the same code running natively here, and every machine is different. So don't read too much into "5 seconds"; read the **ratios**. Even those shift a little between runtimes, because the interpreter finds some kinds of code harder than others: level 4 ends up about 30× faster than level 1 in the browser and over 40× natively. Either way, the order of the levels and the size of the jumps tell the same story.

### Double n, watch the time

The size picker next to the buttons changes n, the number of order lines (there's one customer per 8 lines, so both grow together). Measured natively:

| n | Original | Ratio |
|---|---|---|
| 6,500 | ≈ 20 ms | |
| 13,000 | ≈ 100 ms | 5× |
| 26,000 | ≈ 330 ms | 3.3× |

Parsing and formatting are **linear**: twice the lines, twice the work. Matching is **quadratic**: twice the lines *and* twice the customers, so four times the comparisons. Real timings wobble around that (CPU caches, garbage collection and the linear stages all blur it a little), but they stay well above the 2× a linear job would show. When doubling n roughly quadruples the time, look for a loop inside a loop. It's the quickest growth-rate test there is, and you'll use it in every lesson.

> **Spot it in code review:** before optimizing anything, ask "where does the time go?" and get a number. Then look for `Find`, `First`, `Where`, `Any` or `Contains` on a `List` inside a loop, where both collections grow with the business.

Press **▶ Run**, look at the console output, then move on to level 2.
