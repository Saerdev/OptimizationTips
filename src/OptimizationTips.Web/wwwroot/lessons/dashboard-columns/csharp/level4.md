### Sort the columns by day, so each tile reads only its dates

Every tile has a date range, and level 3 still tests every row's date to find it. If the rows were **in date order**, each range would be one contiguous block, and the tile could jump straight to it.

The days in the window are a small, dense range (365 values), so sorting by day doesn't need `Array.Sort`. A **counting sort** does it in two linear passes:

1. While copying (the same single pass over the objects as level 3), count the orders on each day: `dayStart[d + 1]++`.
2. Add the counts up from left to right. Now `dayStart[k]` is the row where day `k` starts, and day `k`'s rows end where day `k + 1`'s begin.
3. Copy every row into the next free slot of its day (`next[day]++`) in the sorted columns.

No comparisons, and no `day` column in the result: a row's position *is* its date.

### Each tile is now a block of rows

```csharp
int first = dayStart[fromDay - windowStart];
int last = dayStart[toDay - windowStart];
// sum the rows first..last that match the region and status
```

- **No date test per row.** Every row in the block is in range by construction.
- **Short tiles are short.** "Last 7 days" reads about 1,600 rows instead of 83,500. "Last 30 days" reads about 6,900.
- **No month lookup.** A monthly tile sums one block per month (`From.AddMonths(m)` to `From.AddMonths(m + 1)`), so each bar is its own block.

| | Per refresh at 250,000 orders |
|---|---|
| Level 1 | 10.5M object visits through delegates, `decimal` sums, 13 `GroupBy` tables |
| Level 2 | 10.5M object visits, `decimal` sums |
| Level 3 | 250,000 object visits, then 42 × 83,500 rows of 14 bytes |
| Level 4 | 250,000 object visits, a counting sort, then about 1.7M rows of 10 bytes |

The sort is cheap because it only moves small numbers that are already in arrays. It pays off for the same reason as the columns: it's done once and shared by 42 tiles.

### This is how column stores skip data

Real column stores do the same thing at a larger scale. ClickHouse keeps each table sorted by its `ORDER BY` key (often starting with a date) plus a small index of where each block of rows begins, so a query for last week reads only the blocks that can contain last week. Parquet files store the min and max of every column per row group, so readers can skip groups that can't match. When the data is sorted by what you filter on, the fastest rows to scan are the ones you never read.

### Know when this trick is wrong

- **Only for read-heavy snapshots.** The columns are a copy. If the dashboard should show orders the moment they're created, either rebuild the copy on every refresh (as here) or keep it up to date when orders change, and that's real work to get right.
- **Only with many queries.** For one or two tiles, the copy costs more than it saves: use level 2.
- **Only for a small, dense key.** Counting sort needs a key with few distinct values, like days in a year. For arbitrary timestamps or IDs, use `Array.Sort` with the keys, or skip the sort.
- **At real scale, use the real thing.** If you find yourself writing a column store, consider DuckDB (it runs in-process, in .NET too), or doing these aggregates in SQL.
