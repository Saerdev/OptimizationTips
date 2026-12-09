## The ticket

> **GAME-1187:** Playtesters say the game is smooth for the first second and then turns into a slideshow, right when the third wave arrives and the fight gets good. On the low-end laptop in the QA lab the frame time climbs past 100 ms. We can't ship a survival game that stutters exactly when you need to survive.

The game is a top-down wave survival: the player circles the middle of a 3,000 px arena, four turrets guard the corners around them, and enemies (grunts, fast runners and slow, regenerating brutes) pour in from just off screen, a new wave every two-thirds of a second. Each frame the enemies steer toward the nearest target while pushing apart so they don't overlap, the player's gun fires a rotating ring of bullets, the turrets shoot the nearest enemy in range, bullets hit enemies, every hit throws sparks and writes a combat log line, the HUD shows the wave, score, kills, enemy counts, damage per second and the toughest enemy left, and the renderer draws everything in layer and depth order.

The code is built the way many engines teach it: enemies are objects made of components with virtual `Update` and `LateUpdate`, gameplay systems subscribe to C# events, the HUD asks LINQ for its numbers, and the renderer collects sprites and sorts them. Each part is short and reads well. With the first wave on the field it runs fine. By the third wave there are twice as many enemies, and every one of those parts has quietly grown with them.

One `Execute` simulates **120 frames** (two seconds at 60 fps, three waves). The benchmark shows the time per frame against the 16.6 ms budget. Natively the starting code averages about 1.1 ms per frame and gets worse every wave. The browser's WebAssembly interpreter is many times slower than native code, so there it is far over budget.

### Your goal

Make `Solution.Run` at least **25× faster** at the default size (700 enemies in the first wave, 1,400 over the match) while producing **exactly the same match**: the same spawns, kills, hits, score and player damage, the same particles, the same sprites drawn in the same order, the same HUD text every frame and the same last 200 combat log lines. The benchmark compares your result with the starting code, so you'll know immediately if a change altered the game.

This is a whole frame loop, not one function. The bottlenecks come in different kinds and sizes: some loops compare everything with everything, some work is redone every frame although almost nothing changed, some work is done for things nobody will ever see, and the shape of the data itself makes every system slower than it needs to be. Measure each system first (a `Stopwatch` around each call in the frame loop is enough), fix the biggest, and measure again. You can change anything in the solution file, including the classes, as long as the harness's call still compiles.

The separation push is summed in fixed point on purpose (the game wants bit-identical results for lockstep multiplayer), so the order in which you visit neighbours doesn't change the result. The order of hits, log lines, particles and draws does matter.

### What you can use

- [Testing every bullet against every enemy](lessons/bullet-collisions) and [Every unit searches every enemy for a target](lessons/quadtree-queries): a uniform grid instead of all pairs
- [Every component updates itself through a virtual call](lessons/design-ecs): systems that loop over plain arrays instead of objects calling themselves
- [Frame drops when the particles fly](lessons/particle-system): short-lived objects kept in reusable storage
- [Every hit wakes up every health bar](lessons/design-game-events): queue events and process them in one batch
- [Recomputing every unit's stats every frame](lessons/dirty-flag-stats): only redo work when its inputs changed
- [Testing every sprite in the world, every frame](lessons/visibility-culling): decide what's on screen before doing anything else for it
- [Every system allocates its temporaries, every frame](lessons/design-frame-arena): per-frame scratch memory that is reused, not allocated
