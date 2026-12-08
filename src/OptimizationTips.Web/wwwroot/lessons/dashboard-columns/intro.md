## The ticket

> **DASH-342:** The sales overview page takes seconds to load, and the browser freezes while it does. The VP of sales opens it every morning; the regional managers have stopped using it.

The overview shows **9 dashboards** side by side: one for each of the 8 regional managers, plus one for the VP covering all regions. Each dashboard has **36 tiles**: every order status (and "all orders") over six periods, from *last 7 days* to *last 12 months*, with one of them drawn as a bar per month. That's **324 tiles**, and each one is a small query: a region (or all of them), a status (or any), a date range, and a total.

All the orders are already in memory: the service keeps three years of them in a list of order objects that other screens use too. So each tile was written the obvious way, as a query over that list (LINQ in C#, `filter` and `reduce` in JavaScript). Each query is short, readable and correct, and each one is a full scan.

When it was one dashboard of a few tiles over a test database, it was instant. Now the cache holds hundreds of thousands of orders, and one page load walks the list 324 times: **tens of millions** of visits to order objects, each pulled in from somewhere on the heap to look at four of its fields. Nothing here is an algorithmic mistake you can point at in a single line. The problem is *how the data is laid out*, and how many times it's walked.

### What you'll learn

- Why walking a list of objects is slower than it looks: cache lines, and pointer chasing across the heap
- What `decimal` arithmetic costs compared with adding whole numbers of cents
- Struct-of-arrays vs array-of-structs: copying the few fields you need into flat columns, once, and when that copy pays for itself
- Pre-aggregation: adding every order once into a small table of daily totals, with prefix sums, so any date range is two lookups
- Why this is what column stores (Parquet, DuckDB, ClickHouse) and OLAP cubes do
