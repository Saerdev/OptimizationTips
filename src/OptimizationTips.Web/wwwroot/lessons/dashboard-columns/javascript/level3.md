### Copy what the tiles need into typed arrays, once

The tiles only ever look at four fields. So at the start of the page load, walk the objects **once** and copy those four fields into four typed arrays, one per field:

| Column | Type | Per order |
|---|---|---|
| `region` | `Uint8Array`, a small code per region | 1 byte |
| `status` | `Uint8Array`, a small code per status | 1 byte |
| `day` | `Int32Array`, days since 1970-01-01 | 4 bytes |
| `cents` | `Int32Array`, the amount in cents | 4 bytes |

Row `i` of the four arrays is one order. Then each tile is a tight loop over these arrays, comparing small integers and adding them up.

- **Strings become numbers.** A `Map` hands out codes as it meets new values (`"North America"` → 0, ...). A tile looks up its region's code once, and the loop compares two small integers instead of two strings. Column stores call this **dictionary encoding**.
- **Dates become day numbers.** Tiles start and end at midnight UTC, so "`createdAt` in [from, to)" is exactly "day in [fromDay, toDay)". No more `Date` objects in the loop.
- **Cents fit in 32 bits.** One order is at most 199,999 cents, so an `Int32Array` holds it exactly. The sums are ordinary numbers, exact up to 2⁵³.
- **Only rows a tile can show are copied.** No tile looks back more than 12 months, so the two-thirds of orders that are older are skipped during the copy and never scanned again. That leaves *w* = 200,000 rows in the window.

The work is now **O(n + t·w)**: one pass over the *n* orders, then *t* tiles × *w* rows of small numbers.

### Struct-of-arrays vs array-of-structs

An array of order objects is an **array of structs**: all of one order's properties sit together, and the loop has to step over the ones it doesn't need. Typed arrays are a **struct of arrays**: all the values of one field sit together, as raw numbers in one contiguous block of memory. When the loop reads `day[i]`, the cache line it fetches holds the next 15 days too, and a line of `region` holds 64 orders' regions. Every byte fetched is a byte used, and the CPU can see the next reads coming and prefetch them.

| | Bytes per order the tiles must read |
|---|---|
| Level 2 | an order object plus its `Date`, at random addresses |
| Level 3 | 10 bytes, in order, from 4 typed arrays |

The 200,000 rows take about 2 MB, small enough to stay in the CPU's cache from one tile to the next.

### Is the copy worth it? The break-even

The copy isn't free: it visits every object once, does two `Map` lookups per order in the window, and allocates the arrays. It costs about as much as three of level 2's per-tile loops. A page with one or two tiles would be faster with level 2. With 324, the copy is paid once and every tile after that is cheap.

This is exactly how analytical databases store data. **Parquet** files, **DuckDB**, **ClickHouse**, Snowflake and BigQuery all keep tables column by column, with dictionary-encoded strings and plain integers, because aggregate queries ("sum this, where that") touch a few columns of many rows. Apache Arrow, the in-memory column format many of these tools share, is essentially a set of typed arrays plus a standard description of what's in them.

### What's still wasted

Every tile still scans all 200,000 rows: 324 tiles × 200,000 = **65 million** row checks. And most tiles ask overlapping questions: "North America, shipped, last 30 days" and "North America, shipped, last 90 days" add up many of the same orders.
