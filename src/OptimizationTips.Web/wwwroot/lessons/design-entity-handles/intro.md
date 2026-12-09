## The ticket

> **GAME-614:** The tower-defense prototype is fine for the first second of a wave and then sinks below 30 fps as the map fills up. The profiler shows most of the frame inside `World.IsAlive`, which is "just a check". Can someone look at it before the playtest?

The game is a classic tower defense. Squads of enemies (a leader and seven followers) march down the map towards the base. Turrets pick the nearest enemy in range and fire **homing projectiles** at it, which steer towards their target every frame until they hit. Followers keep their leader's pace; when the leader dies, they break formation and each runs at its own speed.

The code is what most of us would write. `Enemy`, `Turret` and `Projectile` are classes, and anything that needs to know about an enemy holds a **reference** to it: a turret has a `Target`, a projectile has a `Target`, a follower has a `Leader`. The `World` owns the list of every enemy, and that list is the single source of truth. Since an enemy can be killed or reach the base at any moment, the code is careful: before using a reference it asks `world.IsAlive(target)`, which checks that the enemy is still in the list. A dangling reference to a dead enemy would mean a turret shooting at a ghost, or a projectile chasing a corpse.

That care is the problem. `List.Contains` walks the list from the front, and it runs for every projectile, every turret and every follower, every frame. With 20 enemies on the map in the prototype, nobody noticed. With hundreds of enemies and hundreds of projectiles in flight, it's a few hundred thousand comparisons per frame, all to answer "yes" or "no".

The harness simulates **300 frames** (5 seconds). Every level must play exactly the same battle: same shots, same kills, same survivors.

### What you'll learn

- Why "is this reference still valid?" is a real question in a game, and what it costs to ask it of a list
- Keeping a set of the living, and the bookkeeping that comes with a second collection
- **Slot maps**: entities in arrays, reused through a free list
- **Generational handles**: index + generation, validated with one comparison, safe even after a slot is reused
- Why handles also fix the memory problem: a reference keeps a dead enemy alive, a handle doesn't
