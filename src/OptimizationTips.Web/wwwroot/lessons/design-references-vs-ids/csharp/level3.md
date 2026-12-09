### Handles into arrays: CSR adjacency and a reused counter array

**The structure change:** when the graph loads, every user gets a **handle**: a dense number `0..n-1`, here simply their position in the input. Everything the engine knows about a user lives at that index in an array, so getting from a handle to the data is an array read, not a lookup. The real user id is only translated at the edges: once per query on the way in (`HandleOf`) and once per suggestion on the way out (`Ids[h]`).

**CSR adjacency.** Instead of one list per user, all friend lists live back to back in one `int[] Targets`, and `Offsets[h]` says where user `h`'s friends start:

```
Offsets:  [0, 3, 5, 9, ...]           user 0's friends are Targets[0..3]
Targets:  [7, 2, 9 | 0, 4 | 1, 8, 3, 6 | ...]
```

`Load` builds it in two passes: count each user's friends, turn the counts into running totals (the offsets), then drop each friend into its user's slice. This is the "compressed sparse row" layout used by graph libraries and sparse matrices. The graph exposes the three columns the query reads (`Offsets`, `Targets`, `Ids`), and the query copies them into locals once.

**One counter array instead of a set and a dictionary.** With handles, "how many mutual friends does this person have in this query?" is `mutual[h]`, one `int` per user. Zero means "not seen yet", so the first increment also tells you a new candidate turned up:

```csharp
int candidate = targets[j];
if (mutual[candidate]++ == 0)        // first mutual friend: a new candidate
    candidates[found++] = candidate;
```

The user and their friends are set to `int.MinValue` before counting: counting up from there never gets back to zero, so they never become candidates (that's the old `excluded` set). Both arrays are allocated once and shared by every query. Clearing 100,000 counters per query would cost more than the query, so each query puts back only the zeros it changed: it already has the list of candidates, and it knows the user's friends.

The ranking pass reads each candidate's count and skips it with one compare when it can't beat fifth place, so `Rules.Offer` only runs for the few that might make the list.

### Why it's faster

| At 100,000 users | Level 2 | Level 3 |
|---|---|---|
| Find a friend list | dictionary lookup | two array reads |
| Per visit | up to 3 hash operations | 1 array increment, 1 compare |
| Allocations per query | a set, a dictionary, their growth | the 5-element result |
| Per visit (native) | ≈ 26 ns | ≈ 3 ns |
| Time per run (native) | ≈ 155 ms | ≈ 16 ms |

About **9×** over level 2 and about **18×** over the original natively. The browser gains more: there, every hash operation is hundreds of interpreted instructions and every call is expensive, while an array increment is a handful. What's left natively is mostly the "new candidate or not" branch, which the CPU can't predict well (about a quarter of visits find someone new), and reading the friend lists of the few friends who live outside the user's community.

### Handles are not ids

A handle only means something inside this graph instance. Rebuild the graph and the numbers may change, so handles must never leak into storage, URLs or other services. That's why `Compute` still takes and returns real user ids, and why the `Dictionary<int, int>` from id to handle is still there: it's used once per query, not once per visit.
