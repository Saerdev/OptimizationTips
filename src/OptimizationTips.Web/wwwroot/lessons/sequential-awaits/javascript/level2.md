### Start them all, then wait for all of them

Calling an `async` function runs it right away, up to its first `await`, and returns a promise. So `userIds.map((id) => api.getUser(id))` **sends all 60 requests** immediately, and gives us an array of 60 pending promises. `Promise.all` then waits for every one of them.

```js
const promises = userIds.map((id) => api.getUser(id)); // all started
return await Promise.all(promises);                    // all finished
```

`Promise.all` resolves to an array in the **same order as the input promises**, regardless of which response came back first, so `profiles[i]` still belongs to `userIds[i]`.

### The math

The API only processes 6 requests at once; the other 54 wait in its queue. So 60 requests take 60 ÷ 6 = **10 round trips** ≈ 200 ms instead of 1.2 s: roughly 6× faster. In a real browser you'd see the same shape in the DevTools Network tab: requests "stalled" in groups of 6.

### Gotchas

- **One failure rejects everything.** `Promise.all` rejects as soon as any promise rejects, and you lose the other results. If partial results are useful (show the comments, fall back to "Unknown user"), use `Promise.allSettled` and check each `status`.
- **The other requests keep going.** A rejection doesn't cancel the rest; pass an `AbortSignal` to `fetch` if you need that.
- **Unbounded fan-out.** Mapping 10,000 IDs fires 10,000 requests and will likely get you rate-limited. For big lists, process in chunks or use a small worker pool that keeps N requests in flight.

The console still shows `API calls: 60`. We stopped waiting in single file, but we're still asking for the same 15 people four times each.
