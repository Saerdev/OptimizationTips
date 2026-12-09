## Takeaways

- **Ask how often the inputs change, not just how fast the code is.** The stats were recomputed 60 times a second for values that changed for 1.5% of units per frame. Making the calculation 9× faster helped; not running it at all helped far more.
- **LINQ in a per-frame loop is mostly overhead.** Iterators, delegates, closures, sort buffers and result lists cost more than the arithmetic they wrap, and they turn into garbage the GC has to collect mid-game. Plain loops and one reused scratch buffer compute exactly the same thing.
- **A deferred query re-runs every time you enumerate it.** Building `modifiers` once and filtering it six times walked the whole pipeline six times.
- **A dirty flag is the simplest correct cache.** Keep the derived value, set a flag whenever an input changes, recompute when the flag is set. One `bool` per object.
- **Time is an input.** Buffs that expire, cooldowns that finish and timers that fire change derived values without any call. Track the next moment something will change (`nextExpiry`) and treat reaching it as an input change.
- **Funnel every change through one place.** The flag is only right if nothing can change an input without setting it: keep the inputs private and change them through methods.

### When *not* to bother

If the value is cheap and nearly every input changes every frame (positions, velocities, a physics state), a dirty flag only adds a branch and a chance to be stale: just compute it. The same goes for a few dozen objects, where level 2's plain loops are already a rounding error. And a cache that's hard to invalidate correctly (many inputs, shared mutable data, inputs owned by other systems) can cost you more in bugs than it saves in milliseconds; measure first, and make sure the slow path is actually the hot one.
