### A tour of the game loop

The harness owns the **scenario** (when and where each enemy spawns, the player's path, the turret positions), the **`Renderer`** that counts and hashes what gets drawn (it ignores anything outside the 1280 × 720 view), the `MatchReport` the game must produce, and `Vec2`, a small 2D point with just the operations the game uses. The match lasts 120 frames, with a new wave every 40. The rest is in the solution file, in this order:

**Entities and components.** An `Enemy` is a plain object with a list of `Component`s. Each frame every component of every enemy gets `Update`, and after all enemies have updated, every component gets `LateUpdate`. `Enemy.Create` gives each kind its radius, speed and health, and its components:

- `SteeringComponent` picks the nearest of the five targets (the player and the four turrets) and heads for it at the enemy's speed, then adds a **separation** push away from every other enemy it overlaps. The push is summed in 1/256 px fixed point so the result doesn't depend on the order the others are visited in.
- `MeleeComponent` damages the player when touching them, at most once every 30 frames (brutes hit for 3, the others for 1).
- `RegenerationComponent` (brutes only) heals 2 health every 30 frames.
- `MoverComponent` applies the velocity in `LateUpdate`, so every enemy steers from the same positions, and keeps the enemy inside the arena.

**`Game`** holds the shared state: the frame, the player's position, the turrets, the enemy, bullet and particle lists, and two C# events, `EnemyHit` and `EnemyKilled`.

**`Weapons.Fire`** shoots a ring of 8 bullets from the player every 3 frames, slowly rotating, and every 6 frames each turret shoots at the nearest living enemy within 450 px.

**`Physics.UpdateBullets`** moves the bullets, then checks each live bullet against the enemies; a bullet hits the first enemy it overlaps (enemies are kept in spawn order), and each hit raises `EnemyHit` (and `EnemyKilled` if it was fatal). Spent bullets and dead enemies are then removed.

**The event listeners**, subscribed when the match starts:

- `ScoreKeeper` adds the damage to the score (and the enemy's maximum health on a kill), counts hits and kills, and keeps a damage history for the HUD's damage per second.
- `CombatLog` formats a line per hit and per kill and keeps the last 200.
- `ParticleSpawner` throws a burst of 8 sparks per hit and 24 per kill. `ParticleSpawner.Update` moves the sparks, slows them down and drops the ones that burned out.

**`Hud.Update`** builds the HUD line every frame: wave, player health, score, kills, enemies alive per kind, damage per second over the last 60 frames, and the toughest enemy's health. Its text is hashed into the report.

**`RenderPrep.Draw`** builds a sprite for every enemy, the player, the turrets, every bullet and every particle, sorts them by layer, then by y (things lower on screen are drawn on top), then by id, and hands them to the renderer.

**`Solution.Run`** is the frame loop: spawn, update and late-update every component, fire, move bullets and collide, update particles, update the HUD, draw. At the end it hashes the combat log.

### What has to stay the same

- Every number in the `MatchReport`, the HUD text on every frame and the last 200 log lines, character for character.
- The draw order of units: by y, ties by id (the player is -1, turret *t* is -2 - *t*). Bullets and particles are only summed, so their order doesn't matter, but which ones are drawn does.
- A bullet hits the lowest-id living enemy it overlaps, and the hits of a frame are scored, logged and turned into sparks in that order.

Press **Run** to see the time per frame, then start measuring.
