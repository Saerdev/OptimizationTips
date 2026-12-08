## Takeaways

- **Count the passes, not just the loops.** Each tile's query was one innocent line. Forty-two of them over the same list is 42 full scans per refresh. When many queries read the same data, the shape of the data matters more than any single query.
- **Memory moves in 64-byte cache lines.** Reading one field of an object pulls in the whole line around it, and a list of objects is a list of addresses scattered across the heap. Scanning objects for 4 of their fields wastes most of every fetch.
- **Struct-of-arrays beats array-of-objects for scans.** Copy the fields you filter and sum into one array each (typed arrays in JavaScript). Every byte the CPU fetches is then a byte you use, and the hardware can prefetch the next ones.
- **Turn values into small numbers.** Strings with few distinct values become byte codes (dictionary encoding), dates become day numbers, money becomes integer cents. Compare and add them with single instructions.
- **`decimal` is exact but slow; integer cents are exact and fast.** In C#, keep `decimal` at the edges (the model, the API, the display), add `long` cents in hot loops, and convert back once at the end. In JavaScript, integer cents in ordinary numbers are exact up to 2⁵³, about 90 trillion dollars.
- **A conversion pays off when it's shared.** The copy costs about as much as a handful of scans. It's worth it for 42 tiles, not for 2. Work out the break-even before you build one.
- **Sort by what you filter on.** Once rows are in date order, a date range is one block of rows, found with two lookups. That's how ClickHouse and Parquet skip data they don't need to read.

### When *not* to bother

For a handful of tiles, or a list of a few thousand orders, level 2's plain loop is plenty fast and much simpler. If the data lives in a database, push the aggregates down to it (`GROUP BY` in SQL is exactly this, done by people who've optimized it for decades), or reach for an embedded analytical engine like DuckDB instead of hand-rolling columns. And if the numbers can be a few minutes stale, the biggest win of all is computing the dashboard once in the background and serving that to every manager, instead of every browser refreshing it on its own.
