### The original: users that reference each other

`Graph.cs` turns the rows the harness loads into objects: one `User` per row, with its profile fields and its friends, exposed as an `IReadOnlyCollection<User>` so only the graph can add friendships. `User` is an entity: it overrides `Equals` and `GetHashCode` so two `User` objects with the same id count as the same user. A `Dictionary<int, User>` finds a user by id.

`Queries.cs` computes suggestions one user at a time:

1. Put the user and their friends in a `HashSet<User> excluded`.
2. For each friend, for each friend of that friend: unless excluded, add one to `mutualFriends[candidate]` in a `Dictionary<User, int>`.
3. Offer every counted candidate to `Rules.Offer`, which keeps the best five.

Loading the graph isn't timed. Only the queries are: one user in twenty, 5,000 queries at the default size.

### Where the time goes

At the default size each query visits about **1,180 friends of friends** and ends up with about **325 candidates**. Every visit costs:

- **Walking the friend list** through `IReadOnlyCollection<User>`: an enumerator object, and an interface call to `MoveNext` and another to `Current` per friend.
- **`excluded.Contains(candidate)`**: the set calls `User.GetHashCode` (a virtual call that reads `Id` from the candidate object), finds the bucket, then calls `User.Equals(object)` (another virtual call, a type check, and a read of both objects) to confirm.
- **`mutualFriends.GetValueOrDefault(candidate)`** and **`mutualFriends[candidate] = ...`**: two more full lookups, each hashing and comparing the object again, in a dictionary that keeps growing (and re-bucketing) as the query finds new people.

The work the loop actually needs per visit is "add one to this person's counter". Everything else is finding the counter.

| At 100,000 users, 5,000 queries | |
|---|---|
| Friends of friends visited | ≈ 5.9 million |
| Hash operations on `User` objects | up to 3 per visit, each with a virtual `GetHashCode` and `Equals` |
| New sets and dictionaries | 2 per query, each grown from empty |
| Time per run (native) | ≈ 290 ms, about 50 ns per visit |

In the browser, where every call and every instruction costs more, this level takes several seconds.

### Why nobody noticed

It's what object-oriented modeling looks like, and with a few thousand users the job took seconds. Encapsulated collections and id-based equality are good habits. The cost is per visit, and the number of visits grows with friends × friends, so the same code gets slower quickly as people make more friends, even when the user count stays put.

Press **▶ Run** for a baseline, then look at what the hot loop actually needs from a `User`: only "which counter do I add to". It never reads the name, the handle or the city.

> **Spot it in code review:** a graph walk or join whose inner loop uses objects as `HashSet` or `Dictionary` keys. Count the visits (friends × friends, orders × lines) and multiply by the hash operations per visit.
