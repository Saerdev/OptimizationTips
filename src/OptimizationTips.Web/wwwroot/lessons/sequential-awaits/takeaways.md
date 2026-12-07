## Takeaways

- **`await` in a loop is sequential.** "Async" means the thread isn't blocked while waiting; it doesn't mean the requests overlap. If the iterations don't depend on each other, the loop is wasting all that waiting time.
- **Start everything, then await everything.** Create the tasks or promises first, then `await Task.WhenAll(...)` / `await Promise.all(...)`. Results come back in the order you started them.
- **Latency adds up, concurrency divides it.** With 20 ms per call, 60 sequential calls take 1.2 seconds. With 6 at a time they take about 10 round trips. You can't make one round trip faster from the client, but you can stop waiting for them one at a time.
- **Don't ask twice.** De-duplicate keys before fetching, and map the results back. Fewer calls is better for you *and* for the service you're calling.
- **Respect the limits.** Real APIs cap concurrency and rate. When the list can be large (thousands of IDs), cap your own concurrency with `Parallel.ForEachAsync` and `MaxDegreeOfParallelism`, a `SemaphoreSlim`, or a small promise pool, rather than firing everything at once.

### When *not* to bother

If each call depends on the previous one (page 2 needs the cursor from page 1, a retry needs the last error), sequential is the correct and only option. If calls have side effects that must happen in order (charging a card, then sending the receipt), keep them sequential. And if the API offers a **batch** endpoint (`GET /users?ids=1,2,3`), one request beats any number of concurrent ones: check for that first.
