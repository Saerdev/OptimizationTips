### The original: ask the engine for every line

```csharp
int bracket = RateEngine.BracketFor(line.WeightGrams);
quotes[i] = rates.QuoteCents(line.Zone, bracket, line.Service);
```

This is the code anyone would write, and it's the right first version: it uses the engine the way its owners intended, and every line's price is computed from the current rate card.

### What one call costs

Open the harness and read `QuoteCents`. For every call it:

1. Builds the service name and a prefix string (`"rate standard "`).
2. Walks the 48 rate lines, and for each one with the right service, `Split`s it, splits the zone range again, and parses the numbers, until a rule matches the zone and the weight.
3. Walks the card again for the 4 surcharge lines, splitting and parsing each one, and adds fuel, remote-zone and service surcharges with `decimal` arithmetic.
4. Rounds to cents.

That's around a dozen `Split` calls, a dozen number parses and a handful of `decimal` multiplications: just under a microsecond natively. Cheap on its own, but the job makes **50,000** of these calls.

### Most of them are repeats

| At 50,000 cart lines | |
|---|---|
| Calls to the engine | 50,000 |
| Possible questions (12 zones × 14 brackets × 4 services) | 672 |
| Different questions actually asked | 652 |
| Calls that repeat an earlier question | **49,348 (98.7%)** |

The console shows `Rate engine calls: 50000` after **Run**. Almost all of the job's time goes into recomputing answers it already had.

### Is it safe to remember the answers?

Only if the function is **pure**: its result depends only on its arguments (and on data that doesn't change while we use it), and calling it has no effects anyone relies on. `QuoteCents` qualifies, *for one rate card*: it reads the card, does arithmetic, and returns. (The `Calls` counter is the harness's instrumentation, not part of the answer.) The job creates one engine for the new rate card and uses it for the whole run, so within a run, the same question always gets the same answer.

> **Spot it in code review:** an expensive call inside a loop whose arguments come from a small set of values: a zone, a currency, a country, a product category, a tax class. Count the distinct argument combinations and compare them to the number of calls.

Press **Run** to see the timing, then move on to level 2.
