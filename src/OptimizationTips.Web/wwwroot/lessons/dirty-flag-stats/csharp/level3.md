### A dirty flag: recompute only what changed

The final stats are a **cache**: a value derived from inputs (base stats, equipment, active buffs) that's kept around. A **dirty flag** is the simplest way to keep a cache correct: one `bool` per unit meaning "an input changed since the stats were last computed".

- Every method that changes an input sets it: `Equip` and `ApplyBuff` both say `dirty = true`.
- `UpdateStats` checks it. If it's clear, the cached stats are still right and it returns immediately. If it's set, it recomputes (the exact calculation from level 2) and clears it.
- It starts out `true`, so the first frame computes everyone's stats.

### Time is an input too

There's one input that changes without anyone calling a method: **the clock**. A Slowed debuff that runs out on frame 45 changes the unit's speed on frame 45, and no event says so. Forget that, and the unit stays slow forever. That's the classic dirty-flag bug: the cache is fast and wrong.

So each unit also remembers `nextExpiry`, the earliest frame one of its buffs runs out. `ApplyBuff` lowers it when a new buff ends sooner (and recomputes it when a refresh pushes a buff's end later). `UpdateStats` compares the frame against it, and only when it's reached does it drop the expired buffs, work out the next expiry, and mark the stats dirty. A typical frame costs two comparisons per unit.

| At 1,500 units, 60 frames | Level 2 | Level 3 |
|---|---|---|
| Full recalculations | 90,000 | 2,799 (1,500 on frame 0, ≈ 22 per frame after) |
| Time natively | ≈ 0.8 ms per frame | ≈ 0.03 ms per frame |

Here **c** is the number of recalculations, so the run costs **O(f·n + c·s·m)**: a cheap check per unit per frame, plus real work only where something happened. Most of the remaining time is the harness's own movement and combat code reading the stats. From roughly 6–8 ms per frame to a small fraction of a millisecond: the stats system has left the profiler.

### Keeping it correct

A dirty flag is a promise that **every** change to an input goes through code that sets it. Here that's easy, because the inputs are private fields and only `Equip` and `ApplyBuff` touch them. It breaks when it isn't: a public `List<Buff>` that other code adds to, a base stat changed by a level-up that nobody wired up, an item whose modifiers get edited in place. If you add a new input, add it to the flag. In a debug build, it's worth recomputing a few units from scratch now and then and asserting they match the cache.

### Going further

With the flag in place, the remaining per-frame cost is visiting every unit just to find out it's clean. A big game can turn the flags into a **dirty list**: `Equip` and `ApplyBuff` push the unit's index onto a list (once), expiries go into a queue sorted by frame, and the stats system only visits those. Here that would save a few microseconds per frame; with 100,000 entities it's worth it. Engines also push the idea further down: cache each stat separately, or let a stat that other stats depend on (strength feeding attack) mark its dependents dirty.
