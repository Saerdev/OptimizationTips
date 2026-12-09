### Arrays of structs, references replaced by indexes

**The structure change:** every class that there are many of becomes a `struct` stored in an array, and every reference becomes an `int` index into another array.

| Level 1 | Level 2 |
|---|---|
| `List<Position>` of objects | `PositionRecord[]`: the structs themselves, back to back |
| `position.Instrument` (reference) | `position.Instrument` (index into `Instruments`) |
| `instrument.LastQuote` (a new object per update) | `LastPrice`, `Bid`, `Ask` inline in the instrument row, updated in place |
| `Currency`, `Sector`, `Book` objects | `int` indexes; rates in a `double[]`, names in `string[]` |
| `Dictionary<Sector, double>` per scenario | `double[]` indexed by sector |
| `Dictionary<Book, double>` for the result | `double[]` indexed by book |
| `List<Trade>` per position | one `List<TradeRecord>` for the day, each with its position's index |

Every field from level 1 is still there; only *where* it lives changed. The loop is the same formula:

```csharp
ref readonly PositionRecord position = ref positions[i];
ref readonly InstrumentRecord instrument = ref instruments[position.Instrument];
double value = position.Quantity * instrument.LastPrice * usdRates[instrument.Currency];
```

### Why it's so much faster

- **The positions are contiguous.** Position `i + 1` is the next 112 bytes in memory. The prefetcher sees the pattern and streams the array in ahead of the loop, so the CPU almost never waits for a position.
- **No hop to the quote.** The latest price is a field of the instrument row, not a separate object allocated at some random point in the day.
- **The instrument is often already cached.** Positions are sorted by ISIN, so the ~5 positions of an instrument are consecutive and reuse the same row. With an index into a 40,000-row array the CPU can also start fetching the instrument before it's done with the position, because the address is simple arithmetic.
- **No hashing.** Four dictionary operations per revaluation became four array reads.

| At 200,000 positions, 12 scenarios | Level 1 | Level 2 |
|---|---|---|
| Objects visited per revaluation | 3–4, scattered | 2 rows, mostly sequential |
| Hash lookups per revaluation | 4 | 0 |
| Time per run (native) | ≈ 200–280 ms | ≈ 5.5 ms |

About **35–50×**, with the same arithmetic in the same order, so the totals match to the last bit.

### What's still wasted

Each `PositionRecord` is 112 bytes, and the stress test reads 16 of them (`Book`, `Instrument`, `Quantity`). The other 96 bytes (average cost, realized P&L, commissions, timestamps, three string references) ride along in every cache line. And the loop still reads all 200,000 rows **12 times**, once per scenario, even though a position's value doesn't depend on the scenario at all.
