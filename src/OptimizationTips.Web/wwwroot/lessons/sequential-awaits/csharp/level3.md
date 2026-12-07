### The fastest request is the one you don't send

Only 15 of the 60 IDs are unique. Fetching each user once is less waiting for us *and* less load on the user service:

1. `userIds.Distinct().ToList()` gives the 15 unique IDs (in first-seen order).
2. `Task.WhenAll` fetches those concurrently.
3. A `Dictionary<int, UserProfile>` indexes the answers, and a final loop rebuilds the list in the **caller's original order**, duplicates included. The caller can't tell anything changed.

### The math

| | Calls | Round trips (6 at a time) | ≈ Time at 20 ms |
|---|---|---|---|
| Level 1 | 60 | 60 | 1,200 ms |
| Level 2 | 60 | 10 | 200 ms |
| Level 3 | 15 | 3 | 60 ms |

The two fixes multiply: concurrency divides the time by up to 6, de-duplication divides the number of calls by 4. Press **Benchmark** to compare. (Running natively on Windows, `Task.Delay` rounds up to the system timer tick of about 15.6 ms, so each 20 ms round trip actually takes about 31 ms there; the ratios stay the same.)

### Variations you'll see in real code

- **Cache across calls.** If several parts of a page load users, share a `Dictionary<int, Task<UserProfile>>` and store the *task*, not the result. A second request for the same ID then awaits the call already in flight instead of starting a new one. `IMemoryCache` or a request-scoped cache does the same at a larger scale.
- **A batch endpoint.** `GET /users?ids=...` turns 15 calls into 1. If the API has one, use it; if you own the API and clients keep doing this, consider adding one.
- **The order matters.** The rebuild loop is what keeps `profiles[i]` matched to `userIds[i]`. Returning just the 15 profiles would be faster still, and wrong.
