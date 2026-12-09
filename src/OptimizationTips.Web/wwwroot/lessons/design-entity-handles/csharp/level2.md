### A `HashSet` of the living

The structure barely changes: `World` keeps a second collection, a `HashSet<Enemy>` of everything alive, next to the list. `Spawn` adds to both, `Destroy` removes from both, and `IsAlive` asks the set:

```csharp
public bool IsAlive(Enemy enemy) => enemy != null && alive.Contains(enemy);
```

`Combat.cs` is untouched. Every system still holds and follows plain references; only the question "does it exist?" got cheaper.

### Why it's faster

A hash set doesn't search. `Contains` computes the object's hash code (for a class without its own `GetHashCode`, an identity hash stored in the object header), jumps to that bucket and compares the one or two entries there. It costs the same with 50 enemies or 5,000, and a "no" costs the same as a "yes".

| Per frame at the default size | Level 1 | Level 2 |
|---|---|---|
| `IsAlive` calls | ≈ 1,020 | ≈ 1,020 |
| Work per call | ≈ 300 list slots | 1 hash + 1–2 compares |

So validation goes from O(r·n) per frame to **O(r)**, and the whole run is **O(f·(r + n))**: moving every enemy and the turrets' radar sweeps are now the biggest costs. The level-1 run spent most of its time asking questions; this one spends most of it playing the game.

### What it costs

- **Two collections to keep in sync.** Every path that adds or removes an enemy has to update both. Forget one and you get either a ghost (in the set, not in the list) or an enemy that can't be targeted. That's a real class of bug, so keep both behind `Spawn`/`Destroy` and never expose the set.
- **`Destroy` still searches.** `Enemies.Remove` scans and shifts the list. It's a few hundred deaths per battle, so it's cheap here, but it's still O(n) per death.
- **References still pin memory.** The dead leader is out of the set, but every follower still points at it, so the GC still can't collect it.
- **Hashing isn't free.** Each lookup reads the object's header (one pointer chase per reference) and then the bucket and entry arrays. Those are cache misses spread all over the heap. Next to "compare two integers" it's slow, and with a thousand lookups a frame you can measure it.

### What's still slow

The data is still a heap of objects pointed at by other objects. Every reference followed is a jump to a random address, and the set is a second structure to jump into. Level 3 replaces the references themselves.
