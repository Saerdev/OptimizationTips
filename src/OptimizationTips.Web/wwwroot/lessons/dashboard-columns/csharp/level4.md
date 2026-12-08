### Add each order once into daily totals

Look at what the tiles actually ask. Every one of them is "the sum of cents for *some regions*, *some statuses*, over *a range of days*". Nobody needs individual orders. So instead of copying the orders and scanning them 324 times, **add them up once**, into a small table:

```csharp
totals[region][(day + 1) * statusCount + status] += cents;
```

One `long[]` per region, with a slot for every (day, status) pair in the window. That's 8 regions × 366 days × 5 statuses: about 14,600 numbers, **117 KB**, however many orders there are. Filling it is the same single pass over the objects as level 3, minus the arrays of rows.

### Prefix sums: any date range in two reads

A tile for "last 90 days" would still have to add 90 daily totals. One more pass fixes that: turn each region's daily totals into **running totals** (prefix sums), so slot `k` holds the sum of days `0 .. k-1`:

```csharp
for (int i = statusCount; i < cents.Length; i++)
    cents[i] += cents[i - statusCount];
```

Now the total for days `[from, to)` is `slot[to] - slot[from]`: **two reads, whatever the range**. A 7-day tile and a 12-month tile cost exactly the same.

A tile adds that up over the cells it covers: one cell for "North America, shipped", 8 × 5 = 40 cells for the VP's "all regions, all orders". A monthly tile does it once per bar. Even the biggest tile is under a thousand array reads, and none of them touches an order.

| | Per page load at 100,000 orders |
|---|---|
| Level 1 | 32.4M object visits through delegates, `decimal` sums, 54 `GroupBy` tables |
| Level 2 | 32.4M object visits, `decimal` sums |
| Level 3 | 100,000 object visits, then 324 × 33,300 rows of 14 bytes |
| Level 4 | 100,000 object visits, then 324 tiles × a few lookups |

The work is now **O(n + t)**: the pass over the *n* orders is the only per-order work, and each of the *t* tiles costs a few lookups. Add a thousand more tiles and the page barely notices.

### This is what OLAP cubes and materialized views do

A table of totals by (region, day, status) is a small **OLAP cube**: measures (cents) pre-aggregated along dimensions (region, day, status), so queries read the totals instead of the facts. Databases offer the same idea as **materialized views** (a stored `GROUP BY` result that's kept up to date), and ClickHouse's `SummingMergeTree` or Snowflake's materialized views exist for exactly this kind of dashboard. Prefix sums are the classic trick for "sum over any range" on top of it.

### Know when this trick is wrong

- **It only answers the questions you built it for.** A new tile filtered by customer, or by city, can't be answered from (region, day, status) totals: add a dimension (and multiply the table's size), or fall back to level 3's columns.
- **Mind the size of the cube.** Every dimension multiplies the cells. Region × day × status is 14,600 cells; add 20,000 customers and it's 290 million, which is bigger than the data. Pre-aggregate only along dimensions with few values.
- **Only sums (and counts) combine this way.** Totals of totals and differences of prefix sums work. Medians and "distinct customers" don't: you can't subtract them.
- **Freshness.** The table is a snapshot. Here it's rebuilt on every page load, which is cheap; a busy system would update it as orders arrive.
