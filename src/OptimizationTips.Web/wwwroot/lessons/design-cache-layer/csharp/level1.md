### The original: one query per read

`CatalogService.GetProduct` asks the repository, and `DatabaseProductRepository.GetById` runs one query. `UpdateProduct` checks its arguments and writes. There's no state anywhere except in the database, so nothing can go stale, nothing needs sizing, nothing needs invalidating. This is the design you start with, and the one you should keep until the numbers say otherwise.

### What a busy morning costs

The harness replays 40,000 requests: 1 in 100 is a write from the stock feed, half a percent are reads from anywhere in the catalog (search results, old links), and the rest go to the 400 popular products, very unevenly (the most popular is read about 15 times as often as the 15th).

| | At 40,000 requests |
|---|---|
| Reads | 39,605 |
| Distinct products read | about 600 |
| Database queries | **39,605** reads + 395 writes |
| Time (native) | about **230 ms**, ~5.8 µs per query |

Every read is a query, so the cost is *r* round trips for *r* reads, no matter how few products are involved. Only about 600 distinct products are read, so roughly **98% of the queries return a row the service fetched moments ago**, which hasn't changed since.

With a real 0.5 ms round trip, this same morning spends about 20 seconds of request time waiting on the database, and the database spends its CPU answering the same 400 questions. That's the ticket.

### Why the design leads here

Nothing in this code is wrong. The point of the repository pattern is that the caller doesn't need to know what `GetById` costs, and that's exactly the problem: from `CatalogService` it looks like a method call. Nobody decided to query the database 40,000 times; it's what "always ask the source of truth" adds up to under skewed traffic.

The fix is to remember answers: **memoization** of `GetById`. Unlike memoizing a pure function, though, the answer here can change (the stock feed writes), so the cache needs a rule for when an entry stops being true, and a limit on how much it keeps.

> **Spot it in code review:** a repository or HTTP client called on the request path with the same keys over and over, and nothing in the code or the metrics saying how often the answer actually changes. Ask for the read/write ratio and the number of distinct keys before arguing about caches.
