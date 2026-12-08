## The ticket

> **DASH-342:** The sales dashboard takes seconds to refresh. Regional managers keep it open all day, and every refresh freezes the page.

The dashboard is a wall of **42 tiles**: *shipped revenue in Western Europe, last 30 days*, *refunds in Oceania, last 90 days*, *paid orders by month, last 12 months*, and so on. Each tile is a small query: a region (or all of them), a status (or any), a date range, and either one total or one bar per month.

All the orders are already in memory: the service keeps three years of them in a list of order objects that other screens use too. So each tile was written the obvious way, as a query over that list (LINQ in C#, `filter` and `reduce` in JavaScript). Each query is short, readable and correct, and each one is a full scan.

With the test data it was instant. In production the cache holds hundreds of thousands of orders, and one refresh walks the list 42 times: **over ten million** visits to an order object. Each visit pulls a fat object in from somewhere on the heap to look at four of its fields. Nothing here is an algorithmic mistake you can point at. The problem is *how the data is laid out*, and how many times it's walked.

### What you'll learn

- Why walking a list of objects is slower than it looks: cache lines, and pointer chasing across the heap
- What `decimal` arithmetic costs compared with adding whole numbers of cents
- Struct-of-arrays vs array-of-structs: copying the few fields you need into flat columns, once
- When that copy pays for itself, and how sorting the columns lets each tile read only its own date range
- Why this is exactly what column stores like Parquet, DuckDB and ClickHouse do
