## Takeaways

- **Count the queries, not the rows.** Every query pays a fixed price: a network round trip, parsing, planning, a connection. 3,000 queries that return one row each are far slower than 3 queries that return 3,000 rows.
- **A query inside a loop over query results is N+1.** In ORM code it hides behind navigation properties. Log the SQL in development and look for the same statement repeated with different ids.
- **Batch with `IN` lists, in pages.** Collect the ids, fetch them in one query per few hundred, and index the results in a dictionary. Respect the database's parameter limit.
- **Better still, ask by the parent's condition.** "The lines of the orders placed today" is one join on the server, with no id lists at all. Then join the pieces in memory with dictionaries.
- **Missing indexes and N+1 compound each other.** Add the index too, but don't stop there: indexed N+1 still waits on N round trips.

### When *not* to bother

If the loop runs a handful of times (the five orders on a customer's account page), N+1 is a few milliseconds and the simple code is fine. Watch for it where N grows with the business: reports, exports, list pages and background jobs. And don't fetch "everything" when the set is unbounded; page it, so a set-based query doesn't become one enormous result.
