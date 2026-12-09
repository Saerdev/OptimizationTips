## The ticket

> **SALES-77:** The "daily sales" export times out on busy days (Black Friday failed twice). The DBA says the reporting replica is handling thousands of tiny queries a minute from this job alone.

Every evening the sales team downloads a report of the day's orders: order number, customer name, country, number of lines and the order total. The code that builds it is the obvious translation of that sentence: load the day's orders, then for each order load its customer and its lines, and add them up.

It's correct, and it was fast enough when the shop had a few dozen orders a day. Each query is quick on its own. But the code makes two of them **per order**: on a day with 1,500 orders that's 3,001 queries, and every one of them pays the full price of a query: the round trip, the parsing, the planning and, as it turns out, a scan of a table that's missing an index.

This pattern is so common it has a name: the **N+1 query problem**. One query for the list, then N more, one per item. ORMs make it easy to write without noticing (`order.Customer.Name` can be a query), so it's one of the first things to look for when a page or a job that "only reads a bit of data" is slow.

### What you'll learn

- Why the number of queries matters more than how much each one returns
- Batching lookups into `WHERE id IN (...)` lists, and why the lists need a size limit
- Set-based queries: asking for everything by the same condition as the parent, and joining in memory with dictionaries
- How to spot N+1 in code review and in database logs
