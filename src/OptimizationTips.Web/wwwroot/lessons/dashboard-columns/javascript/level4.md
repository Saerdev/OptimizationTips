### Add each order once into daily totals

Look at what the tiles actually ask. Every one of them is "the sum of cents for *some regions*, *some statuses*, over *a range of days*". Nobody needs individual orders. So instead of copying the orders and scanning them 324 times, **add them up once**, into a small table:

```js
totals[region][status][day + 1] += o.amountCents;
```

One `Float64Array` of daily totals per (region, status) pair, created the first time that pair shows up: 8 regions × 5 statuses × 366 days, about 14,600 numbers (**117 KB**), however many orders there are. Filling it is the same single pass over the objects as level 3, minus the arrays of rows. (A `Float64Array` holds whole numbers of cents exactly, up to 2⁵³.)

### Prefix sums: any date range in two reads

A tile for "last 90 days" would still have to add 90 daily totals. One more pass fixes that: turn each pair's daily totals into **running totals** (prefix sums), so slot `k` holds the sum of days `0 .. k-1`:

```js
for (let k = 1; k <= windowDays; k++) cents[k] += cents[k - 1];
```

Now the total for days `[from, to)` is `cents[to] - cents[from]`: **two reads, whatever the range**. A 7-day tile and a 12-month tile cost exactly the same.

A tile adds that up over the pairs it covers: one pair for "North America, shipped", 8 × 5 = 40 pairs for the VP's "all regions, all orders". A monthly tile does it once per bar. Even the biggest tile is under a thousand array reads, and none of them touches an order.

| | Per page load at 600,000 orders |
|---|---|
| Level 1 | 194M object visits through callbacks, 882 temporary arrays |
| Level 2 | 194M object visits |
| Level 3 | 600,000 object visits, then 324 × 200,000 rows of 10 bytes |
| Level 4 | 600,000 object visits, then 324 tiles × a few lookups |

The work is now **O(n + t)**: the pass over the *n* orders is the only per-order work, and each of the *t* tiles costs a few lookups. Add a thousand more tiles and the page barely notices.

### This is what OLAP cubes and materialized views do

A table of totals by (region, day, status) is a small **OLAP cube**: measures (cents) pre-aggregated along dimensions (region, day, status), so queries read the totals instead of the facts. Databases offer the same idea as **materialized views** (a stored `GROUP BY` result that's kept up to date), and ClickHouse's `SummingMergeTree` or Snowflake's materialized views exist for exactly this kind of dashboard. Prefix sums are the classic trick for "sum over any range" on top of it.

### Know when this trick is wrong

- **It only answers the questions you built it for.** A new tile filtered by customer, or by city, can't be answered from (region, day, status) totals: add a dimension (and multiply the table's size), or fall back to level 3's columns.
- **Mind the size of the cube.** Every dimension multiplies the cells. Region × day × status is 14,600 cells; add 20,000 customers and it's 290 million, which is bigger than the data. Pre-aggregate only along dimensions with few values.
- **Only sums (and counts) combine this way.** Totals of totals and differences of prefix sums work. Medians and "distinct customers" don't: you can't subtract them.
- **Freshness.** The table is a snapshot. Here it's rebuilt on every page load, which is cheap; a busy system would update it as orders arrive.
