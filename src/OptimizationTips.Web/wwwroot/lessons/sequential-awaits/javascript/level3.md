### The fastest request is the one you don't send

`new Set(userIds)` drops the duplicates, and a `Set` remembers insertion order, so `[...new Set(userIds)]` is the 15 unique IDs in first-seen order. Fetch those concurrently, index the results in a `Map`, and rebuild the full list in the caller's original order:

```js
const byId = new Map(fetched.map((profile) => [profile.id, profile]));
return userIds.map((id) => byId.get(id));
```

The caller gets the same 60 profiles, in the same order. Duplicates even share one object, which is less memory too.

### The math

| | Calls | Round trips (6 at a time) | ≈ Time at 20 ms |
|---|---|---|---|
| Level 1 | 60 | 60 | 1,200 ms |
| Level 2 | 60 | 10 | 200 ms |
| Level 3 | 15 | 3 | 60 ms |

Concurrency divides the waiting by up to 6; de-duplication divides the calls by 4. The two multiply. Press **Benchmark** to compare.

### Variations you'll see in real code

- **Cache the promise, not the value.** Keep a `Map` from id to the *promise* returned by `getUser`. A second request for an ID that's still loading awaits the same promise instead of firing another call. This is what libraries like DataLoader, React Query and SWR do for you.
- **A batch endpoint.** If the API supports `GET /users?ids=...`, one request beats 15 concurrent ones.
- **Keep the order.** Returning just `fetched` would be shorter, and wrong: the comments list needs `profiles[i]` to match `userIds[i]`.
