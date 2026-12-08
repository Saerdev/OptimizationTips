### Copy what the tiles need into typed arrays, once

The tiles only ever look at four fields. So at the start of the refresh, walk the objects **once** and copy those four fields into four typed arrays, one per field:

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
- **Only rows a tile can show are copied.** No tile looks back more than 12 months, so the two-thirds of orders that are older are skipped during the copy and never scanned again.

### Struct-of-arrays vs array-of-structs

An array of order objects is an **array of structs**: all of one order's properties sit together, and the loop has to step over the ones it doesn't need. Typed arrays are a **struct of arrays**: all the values of one field sit together, as raw numbers in one contiguous block of memory. When the loop reads `day[i]`, the cache line it fetches holds the next 15 days too, and a line of `region` holds 64 orders' regions. Every byte fetched is a byte used, and the CPU can see the next reads coming and prefetch them.

| | Bytes per order the tiles must read |
|---|---|
| Level 2 | an order object plus its `Date`, at random addresses |
| Level 3 | 10 bytes, in order, from 4 typed arrays |

The 133,000 rows in the window take about 1.3 MB, which fits in the CPU's cache. After the first tile, the other 41 barely touch main memory.

### Is the copy worth it? The break-even

The copy isn't free: it visits every object once, does two `Map` lookups per order in the window, and allocates the arrays. It costs about as much as a few of level 2's per-tile loops. A refresh with only two tiles would be faster with level 2. With 42, the copy is paid once and every tile after that is cheap. The more queries share one copy, the better it gets.

This is exactly how analytical databases work. **Parquet** files, **DuckDB**, **ClickHouse**, Snowflake and BigQuery all store tables column by column, with dictionary-encoded strings and plain integers, because aggregate queries ("sum this, where that") touch a few columns of many rows. Apache Arrow, the in-memory column format many of these tools share, is essentially a set of typed arrays plus a standard description of what's in them.

### What's still wasted

Every tile still scans all 133,000 rows and tests each row's date, even the 7-day tiles that need 2% of them. Monthly tiles also look up the month of every matching row.
