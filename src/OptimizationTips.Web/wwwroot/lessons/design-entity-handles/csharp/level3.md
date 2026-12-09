### A slot map with generational handles

This level changes the structure, not just a lookup. Enemies are no longer objects: they live in an `EnemyPool`, a **slot map** of parallel arrays (`Positions`, `Speeds`, `Health`, `Leaders`, ...) where enemy number *i* is slot *i* of every array. Turrets and projectiles become structs stored inline in arrays. And everything that used to hold an `Enemy` reference now holds an `EnemyHandle`:

```csharp
public readonly record struct EnemyHandle(int Index, int Generation);
```

### How a handle stays honest

Each slot has a **generation** counter. Spawning into a slot hands out `(slot, generation)`. Destroying the enemy **increments** the slot's generation and pushes the slot onto a free list. So:

- Validating a handle is one array read and one comparison: `generations[h.Index] == h.Generation`. No search, no hash.
- When the slot is **reused** for a new enemy, old handles still carry the old generation and still fail. A projectile fired at the dead enemy can't accidentally home in on the newcomer in the same slot. That's exactly what a plain index (or a pooled object with an `IsDestroyed` flag) gets wrong.
- Generation 0 is never handed out, so `default(EnemyHandle)` means "no target", like `null` did.

```text
slot 7:  gen 3  "grunt #812"    handle (7,3) valid
destroy: gen 4  (free)          handle (7,3) stale
spawn:   gen 4  "brute #1040"   handle (7,3) still stale, (7,4) valid
```

Once validated, the handle *is* the lookup: `Positions[h.Index]`. In level 1 those were two separate costs, a list scan then a pointer chase.

### What else changes

- **Destroy is O(1).** Clear the slot, bump the generation, push the index on the free list. Nothing is searched or shifted.
- **Iteration walks arrays.** Moving enemies and the radar sweep read `Positions` and `Occupied` front to back; there are holes where dead enemies were, but no pointers. Projectiles are compacted in place with a write index, keeping firing order.
- **Dead enemies don't pin memory.** A handle is two integers, so a follower holding its dead leader's handle keeps nothing alive, and the slot is reused by the next spawn.

| Per frame at the default size | Level 2 | Level 3 |
|---|---|---|
| Validate a reference | hash + header read + bucket compare | 1 array read + 1 compare |
| Follow it | pointer chase to a heap object | index into an array |
| Destroy | set remove + list search + shift | O(1) |
| Allocations during the battle | every enemy and projectile | none (arrays grow by doubling) |

Still **O(f·(r + n))**, with a much smaller constant: natively it's now a few microseconds per frame, a tiny fraction of the 16.6 ms budget even in the browser.

### Getting the details right

Every level must play the same battle, so a few rules matter:

- **Ties.** "Nearest enemy" breaks ties by spawn id, not by storage order, because slots and list positions differ.
- **Order of removal.** Enemies that reach the base are removed after *all* enemies have moved, as in level 1, so a follower moved after its leader still sees the leader alive this frame.
- **Projectile order.** Projectiles update in firing order in every level; who lands the killing blow, and which shots fizzle, depends on it.

### Gotchas

- A handle can outlive the pool: validate before every use, every frame, the same way the original did. It's just cheap now.
- If the generation counter can wrap around (a `byte` or a few bits packed into a 32-bit id), a very old handle can come back to life. 32 bits is plenty for a game session.
- Code that needs an object (a UI panel, a debugger) gets a handle and asks the pool. That indirection is the price; the next section covers it.
