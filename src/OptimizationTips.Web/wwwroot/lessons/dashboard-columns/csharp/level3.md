### Copy what the tiles need into columns, once

The tiles only ever look at four fields. So at the start of the page load, walk the objects **once** and copy those four fields into four plain arrays, one per field:

| Column | Type | Per order |
|---|---|---|
| `region` | `byte[]`, a small code per region | 1 byte |
| `status` | `byte[]`, the enum's value | 1 byte |
| `day` | `int[]`, days since 0001-01-01 | 4 bytes |
| `cents` | `long[]`, the amount in whole cents | 8 bytes |

Row `i` of the four arrays is one order. Then each tile is a tight loop over these arrays, comparing small integers and adding `long`s.

- **Regions become numbers.** A `Dictionary<string, int>` hands out codes as it meets new regions (`"North America"` → 0, ...). A tile looks up its region's code once, and the loop compares two bytes instead of two strings. Column stores call this **dictionary encoding**.
- **Dates become day numbers.** Tiles start and end at midnight, so "`CreatedAt` in [From, To)" is exactly "day in [fromDay, toDay)".
- **Money becomes whole cents.** `(long)(o.Amount * 100)` is exact for amounts with two decimal places, and adding `long`s is a single instruction. The tile converts its sum back with `cents / 100m` at the very end, so the result is the same `decimal` as level 1's.
- **Only rows a tile can show are copied.** No tile looks back more than 12 months, so the two-thirds of orders that are older are skipped during the copy and never scanned again. That leaves *w* = 33,300 rows in the window.

The work is now **O(n + t·w)**: one pass over the *n* orders, then *t* tiles × *w* rows of small numbers.

### Struct-of-arrays vs array-of-structs

A `List<Order>` is an **array of structs** (here, of objects): all of one order's fields sit together, and the tile has to step over the fields it doesn't need. The columns are a **struct of arrays**: all the values of one field sit together. When the loop reads `day[i]`, the cache line it fetches holds the next 15 days too, and a line of `region` holds 64 orders' regions. Every byte fetched is a byte used, and the CPU can see the next reads coming and prefetch them.

| | Bytes per order the tiles must read |
|---|---|
| Level 2 | an `Order` (~128 bytes, at a random address) |
| Level 3 | 14 bytes, in order, from 4 arrays |

The 33,300 rows take under 0.5 MB in total, which fits in the CPU's cache. After the first tile, the other 323 barely touch main memory.

### Is the copy worth it? The break-even

The copy isn't free: it visits every object once, does a dictionary lookup and a `decimal` multiply per order in the window, and allocates the arrays. On this data it costs about as much as **seven** of level 2's per-tile loops. A page with only a few tiles would be faster with level 2. With 324, the copy is paid once and every tile after that is cheap.

This is exactly how analytical databases store data. **Parquet** files, **DuckDB**, **ClickHouse**, Snowflake and BigQuery all keep tables column by column, with dictionary-encoded strings and plain integers, because aggregate queries ("sum this, where that") touch a few columns of many rows.

### What's still wasted

Every tile still scans all 33,300 rows: 324 tiles × 33,300 = **10.8 million** row checks. And most tiles ask overlapping questions: "North America, shipped, last 30 days" and "North America, shipped, last 90 days" add up many of the same orders.
