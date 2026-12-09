## The ticket

> **GAME-530:** Big sieges drop to 40 fps on the minimum-spec laptop. The profiler's top entry is `Unit.UpdateStats`, at about 7 ms per frame with 1,500 units on the field, and it allocates so much that a gen-0 collection runs every few frames.

Every unit in the game has six stats: max health, attack, defense, speed, crit chance and crit damage. The number the combat code uses is the **base stat** plus everything that modifies it: up to four pieces of **equipment** (a sword with +12 attack, a helmet with +10% defense) and a list of **buffs and debuffs** (War Cry: +20% attack for 5 seconds; Slowed: -30% speed). Modifiers stack in the usual RPG way, ordered by priority: flat bonuses first, then additive percentages, then multiplicative ones, with a custom order for the odd designer special.

The stats system was written to be obviously correct: every frame, for every unit, gather all its modifiers with LINQ, sort them by priority, and compute the six stats from scratch. Nothing can ever be stale, because nothing is ever cached. With a few dozen units in the early prototype, nobody noticed it.

Now look at what actually changes. In one second of a big battle at the default size, about **1.5% of the units** get a new buff, swap a piece of gear, or have a buff run out in any given frame. The other 98.5% rebuild exactly the same numbers they had 16 ms ago. At 60 frames per second you have **16.6 ms per frame** for everything; this system alone spends about 7 ms of it natively, and many times that in the browser.

The harness simulates **60 frames** (one second). Movement and combat read every unit's stats every frame, and a checksum of all stats is taken every 20 frames, so every level must have the right numbers on every frame, not just at the end.

### What you'll learn

- What LINQ costs in a per-frame update: iterators, closures, sort buffers and a deferred query that re-runs for every stat
- Rewriting a LINQ pipeline as plain loops with one reused scratch buffer, without changing a single result
- **Dirty flags**: cache a derived value and recompute it only when one of its inputs changed
- Why time is an input too: a buff that expires changes the stats even though nobody touched the unit
- The rule that keeps a dirty flag correct: every change goes through code that sets the flag
