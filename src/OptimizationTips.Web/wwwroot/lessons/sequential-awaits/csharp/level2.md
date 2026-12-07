### Start them all, then wait for all of them

An `async` method starts running as soon as you call it, and hands back a `Task` that completes later. So the fix is to **call** the method for every ID first, and only then **await**:

```csharp
var tasks = userIds.Select(id => api.GetUserAsync(id)); // nothing awaited yet
UserProfile[] profiles = await Task.WhenAll(tasks);     // starts them, waits for all
```

`Task.WhenAll` enumerates the `Select`, which starts all 60 calls, then completes when the last one finishes. Its result array is in the **same order as the tasks**, not in the order they finished, so `profiles[i]` still belongs to `userIds[i]`.

### The math

The API serves 6 requests at a time; the rest queue for a free connection. So 60 requests take 60 ÷ 6 = **10 round trips** ≈ 200 ms instead of 60 ≈ 1.2 s. Roughly 6× faster, and the limit, not our code, is now the bottleneck.

### Gotchas

- **The `Select` is lazy.** Nothing starts until something enumerates it. That's fine here because `WhenAll` does it immediately, but if you enumerate `tasks` twice you start every request twice. Add `.ToList()` if you'll reuse it.
- **Errors:** if any call fails, `await Task.WhenAll` throws the first exception, after *all* tasks have finished. The other failures are in the task's `Exception` property.
- **Unbounded fan-out.** Here 60 tasks is fine. For 10,000 IDs you'd queue 10,000 requests at once and probably get rate-limited. Use `Parallel.ForEachAsync` with `MaxDegreeOfParallelism`, or a `SemaphoreSlim`, to cap it.
- Never "fix" the loop with `.Result` or `.Wait()`. That blocks a thread, risks deadlocks, and in a browser (single-threaded) it simply hangs.

The console still says `API calls: 60`. We're waiting less, but asking for the same 15 users over and over.
