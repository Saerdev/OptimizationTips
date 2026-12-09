### The original: a domain model of small objects

The design is textbook object-oriented code. `Model.cs` has one class per concept: `Book`, `Sector`, `Currency`, `Quote`, `Instrument`, `Trade` and `Position`, each with the fields the business uses, and references between them. `Portfolio.Load` replays the day: every trade creates or updates a `Position` (and is kept in its `Trades` list), every price update replaces the instrument's `LastQuote` with a new immutable `Quote`. At the end, positions are sorted by ISIN and book, like the report.

`Risk.cs` is just as direct. `AppliedScenario` turns a scenario's names into `Dictionary<Sector, double>` and `Dictionary<Currency, double>`, and `PnlOf(position)` reads like the formula:

```csharp
double value = position.MarketValueUsd;  // Quantity * Instrument.LastPrice * Instrument.Currency.UsdRate
double shocked = value * (1 + sectorShocks[...Sector]) * (1 + currencyShocks[...Currency]);
return shocked - value;
```

Nothing here would fail a review. Every class is small, cohesive and easy to test.

### Where the time goes

At the default size there are 200,000 positions, 40,000 instruments, about 600,000 trades and 200,000 quotes, and 12 scenarios: **2.4 million** revaluations per run. For each one, the CPU has to fetch:

| Step | What it reads |
|---|---|
| `positions[i]` | a reference, then the `Position` object it points to |
| `.Instrument` | another object, somewhere else |
| `.LastQuote.Price` | a third object, allocated whenever that price last changed |
| `.Currency.UsdRate` | a fourth (only 8 of them, so usually cached) |
| shocks and the book total | 4 dictionary operations: hash the key, find the bucket, compare |

That's about **100 ns per revaluation** natively, ≈ 200–280 ms per run, for maybe 10 ns of arithmetic.

### Why pointer chasing is slow

A CPU core can do several multiplications per nanosecond, but fetching a value from main memory takes around **80–100 ns**. Caches hide that: the CPU keeps recently used memory close by, in 64-byte **cache lines**, and when it sees you reading memory in order it fetches the next lines before you ask (the *prefetcher*).

This model defeats both. The objects were allocated *during the day*, in the order events arrived: a `Position`, then a few `Trade`s for other positions, a `Quote`, a `List` growing its array, another `Position`. They're scattered across a heap of well over 100 MB, far larger than any cache. Sorting the list by ISIN only reorders the *references*; the objects stay where they were allocated. So walking the list jumps around memory, every jump is a likely cache miss, and the next address isn't known until the current object has arrived, so the misses can't overlap.

And each 64-byte line that does arrive is mostly data the stress test doesn't need: a `Position` is about 136 bytes, of which it reads 8 (`Quantity`), plus two references to follow. The rest is object headers, trade history, average cost, counterparties.

> **Spot it in code review:** a hot loop over many objects that follows two or more references per item (`a.B.C.Value`), especially when the objects were created over time rather than all at once; dictionaries keyed by objects looked up inside that loop.

Press **Run** to see the timing, then move on to level 2.
