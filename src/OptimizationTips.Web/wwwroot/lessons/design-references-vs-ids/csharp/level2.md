### Ids instead of references

**The structure change:** users stop pointing at each other. A `UserProfile` holds only its own fields, and the graph keeps each friend list as an array of ids, handed out read-only:

```csharp
readonly Dictionary<int, UserProfile> _profiles = new();
readonly Dictionary<int, int[]> _friendIds = new();

public ReadOnlySpan<int> FriendsOf(int userId) => _friendIds[userId];
```

The query is the same algorithm with `int` where `User` was: a `HashSet<int> excluded` and a `Dictionary<int, int> mutualFriends`.

This is a common first step, and it brings real benefits beyond speed: a profile can be loaded, cached or serialized on its own without dragging the whole graph along, and an id means the same thing in the database, in a log line and in an API response.

### Why it's faster

- **Hashing an int is the int.** The set and the dictionary use the built-in comparer for `int`, which the JIT inlines: no virtual `GetHashCode`, no virtual `Equals(object)` with a type check, no trip into the candidate's object.
- **A friend list is plain data.** Once friends are numbers instead of objects, the list can be a fixed `int[]` built at load time. Walking a `ReadOnlySpan<int>` is an indexed loop: no enumerator object, no interface calls per friend.
- **Smaller.** 4 bytes per friend instead of an 8-byte reference to an object elsewhere.

| At 100,000 users | Level 1 | Level 2 |
|---|---|---|
| Hash key | `User` (virtual hash and equality) | `int` (inlined) |
| Walk a friend list | interface enumerator | indexed span |
| Per visit (native) | ≈ 50 ns | ≈ 26 ns |
| Time per run (native) | ≈ 290 ms | ≈ 155 ms |

About **1.9×**.

### What's still slow

Every friend of a friend is still up to three hash-table operations, and every friend list is a dictionary lookup first. Ids are just names: to get from a name to the data you still have to look it up. The ids here happen to be 10,000 + an index, but nothing in the design is allowed to rely on that, so there's no way around the dictionary. And each query still builds a set and a dictionary from scratch and throws them away.
