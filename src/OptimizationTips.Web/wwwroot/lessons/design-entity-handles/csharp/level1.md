### The original: object references, validated with `List.Contains`

The structure is textbook object-oriented: one class per kind of thing, objects pointing at each other, and one owner (`World`) that knows what exists. `World.cs` holds the model; `Combat.cs` runs the frame in three steps: move the enemies, update the turrets, update the projectiles.

Every one of those steps follows a reference to an enemy, and every time it first asks:

```csharp
public bool IsAlive(Enemy enemy) => enemy != null && Enemies.Contains(enemy);
```

It has to ask *someone*, because a reference on its own can't tell you whether the enemy still exists. Killing an enemy removes it from `World.Enemies`, but the turrets, projectiles and followers that point at it still hold a perfectly valid C# reference. The object is still there; it's just not in the game any more.

### Counting the work

The letters for this lesson: **f** frames (300), **n** enemies alive, **r** references followed per frame. At the default size (250 enemies at the start, 62 turrets):

| Per frame, on average | |
|---|---|
| Enemies alive | ≈ 730 (1,200 by the end) |
| Projectiles in flight | ≈ 330 |
| `IsAlive` calls (projectiles + turrets + followers) | ≈ 1,020 |
| List slots compared by `Contains` | ≈ 314,000 |

Over the 300 frames that's **94 million comparisons** for 306,000 yes/no answers. A `Contains` that finds its enemy walks half the list on average. One that *doesn't* find it walks the whole list, and those are common: every projectile whose target was killed by an earlier shot (two thirds of them, in a busy wave) and every follower whose leader is dead, which asks again every single frame for the rest of the battle.

Both n and r grow with the size of the wave, so the cost is **O(f·r·n)**: double the enemies and each frame costs about four times as much. Natively that's around **0.45 ms per frame**; in the browser's WebAssembly interpreter, many times that, and a good chunk of the 16.6 ms budget goes on asking whether enemies exist.

### Two smaller costs

- **`Destroy` is a search too.** `List.Remove` finds the enemy (another scan) and shifts everything after it one slot left.
- **Dead enemies stay in memory.** A follower's `Leader` field keeps the dead leader's object reachable until the follower dies too, so the garbage collector can't reclaim it. In a long session, references in scripts, UI widgets and AI blackboards can pin thousands of "dead" objects.

> **Spot it in code review:** `list.Contains(x)`, `IndexOf` or `Any(e => e == x)` used to check that an object still exists, inside code that runs per entity per frame. Also: an `IsDestroyed` flag on a pooled object (the next spawn reuses the object and the flag says "alive" again).

Press **Run** to see the timing, then move on to level 2.
