## Change request: a Poisoned status that spreads

> **GAME-518:** Design wants poison swamps next sprint. Poisoned slimes take damage over time, and every half second the poison jumps to any slime close by. Once a slime has had it, it's immune.

The harness for this change adds a list of slimes that start poisoned (one in a hundred) and the rules, in `Harness`:

- A poisoned slime takes `PoisonDps` damage per second for `PoisonFrames` frames, **after** lava and regeneration have had their turn. Poison can kill (the slime respawns as usual and stays poisoned). When it wears off, the slime is immune for the rest of the game.
- Every `SpreadEvery` frames (29, 59, 89, 119), **after everything has moved**, each slime that is still poisoned infects every slime that has never been poisoned within `SpreadRadius`.
- A fresh infection starts the **next** frame: it does no damage and doesn't spread on the frame it was caught.
- `Report.Infected` counts every slime that was ever poisoned, including the first ones.

Implement it twice: in the GameObject design (level 1) and in the archetype ECS (level 4). Your code compiles against the new harness as it is; until you add the feature it reports 0 poisoned. Both versions must produce the same result line, and the ECS one should stay far ahead.

### In the GameObject design

The poison itself is the part this design is good at: a `Poisoned` component with `FramesLeft`, whose `Update` calls `TakeDamage` and counts down. It's self-contained, and adding it to a slime puts it at the end of the component list, so it ticks after `Regeneration`, as the rules ask.

Spreading is the awkward part, because it isn't something one object does to itself:

- **It needs everyone to have moved first.** During `Update`, half the slimes have moved this frame and half haven't. So the engine needs a second phase: `Component.LateUpdate`, `GameObject.LateUpdate`, and a second loop over every object in `Game.Run`. That's a change to the base class of every component, and it costs another 99,000 virtual calls per frame for the 99,000 components that don't care.
- **It needs to find other slimes.** A component only knows its own GameObject. The world needs a registry (`World.Slimes`, filled by the prefab) and a frame counter.
- **New components join the pass you're in.** A slime infected during `LateUpdate` gets its `Poisoned` component immediately, and if that slime comes later in the list, its `LateUpdate` runs this same frame and spreads again. The reference uses an `incubating` flag to stop that. Bugs like this, where the result depends on the order objects happen to be in, are typical of callbacks that change the world mid-pass.

### In the archetype ECS

- **Data:** a `Poisoned` bit, a `Poisoned { FramesLeft }` struct and its column. Immunity is free: a slime that has the component (even at 0 frames left) can't catch it again.
- **Two systems:** `Poison` (damage over time) and `Spread`, added to the frame loop right after `Regenerate`. "After lava and regeneration" and "after everything has moved" are simply where those two lines go.
- **A query with an exclusion:** the targets are tables with `Transform | Health` and *without* `Poisoned`. Because a poisoned slime moves to the table `Slime + Poisoned`, the spread loop only visits slimes that can still catch it, while `Seek`, `Move`, `Lava` and `Regenerate` match both tables and keep working with no changes.
- **The structural change:** adding a component moves the entity's row to another table (`World.AddComponent`, `Archetype.MoveRowTo`, `Archetype.RemoveRow`). Infections are collected in a list during the loops and applied afterwards, so no table changes while it's being iterated, and "a fresh infection starts next frame" falls out naturally.

The structural-change code is the biggest part of the ECS answer, and it's engine code: you'd write it once, or get it from a library, and every later feature reuses it.

### What to notice

| | GameObject design | Archetype ECS |
|---|---|---|
| New behaviour code | one component class | two systems |
| Engine changes | a new update phase on every component, a slime registry, a frame counter | row moves between tables, exclusion in queries |
| Order of effects | implied by the order components were added; needs a flag to be correct | written down once, in `Game.Run` |
| Time at 20,000 entities | ≈ 210–250 ms (was ≈ 170 ms) | ≈ 2.5 ms (was ≈ 2.3 ms) |

The object design made the *local* part of the feature easy and the *cross-entity* part hard, and the new update phase made every frame slower for every object in the level. The ECS made you write more plumbing, but the feature is two small loops in a visible order, and the frame cost grew only by the work the feature actually does.
