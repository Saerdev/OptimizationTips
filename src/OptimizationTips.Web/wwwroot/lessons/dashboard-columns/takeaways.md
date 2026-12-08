## Takeaways

- **Count the passes, not just the loops.** Each tile's query was one innocent line. 324 of them over the same list is 324 full scans per page load. When many queries read the same data, the shape of the data matters more than any single query.
- **Memory moves in 64-byte cache lines.** Reading one field of an object pulls in the whole line around it, and a list of objects is a list of addresses scattered across the heap. Scanning objects for 4 of their fields wastes most of every fetch.
- **Struct-of-arrays beats array-of-objects for scans.** Copy the fields you filter and sum into one array each (typed arrays in JavaScript). Every byte the CPU fetches is then a byte you use, and the hardware can prefetch the next ones. That's how Parquet, DuckDB and ClickHouse store tables.
- **Turn values into small numbers.** Strings with few distinct values become byte codes (dictionary encoding), dates become day numbers, money becomes integer cents. Compare and add them with single instructions.
- **`decimal` is exact but slow; integer cents are exact and fast.** In C#, keep `decimal` at the edges (the model, the API, the display), add `long` cents in hot loops, and convert back once at the end. In JavaScript, integer cents in ordinary numbers are exact up to 2⁵³, about 90 trillion dollars.
- **A conversion pays off when it's shared.** Copying into columns costs about as much as a few scans of the objects. It's worth it for 324 tiles, not for 2. Work out the break-even before you build one.
- **If every query is a sum, sum once.** When all the questions are "total of X by a few small dimensions over a range", add each record once into a table of totals and answer from that. Prefix sums make any range two lookups. That's an OLAP cube, or a materialized view.

### When *not* to bother

For a handful of tiles, or a few thousand orders, level 2's plain loop is plenty fast and much simpler. If the data lives in a database, push the aggregates down to it (`GROUP BY` in SQL is exactly this, done by people who've optimized it for decades), or use an embedded analytical engine like DuckDB instead of hand-rolling columns. And if the numbers can be a few minutes stale, the biggest win is computing the dashboards once in the background and serving the result to everyone, instead of every browser working it out on its own.
