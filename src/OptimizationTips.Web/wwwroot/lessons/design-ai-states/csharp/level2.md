### An enum state machine, sensing once per perception tick

**The structure change:** the tree of node objects is gone. Each unit has an explicit `State` (the `Activity` enum: Patrol, Chase, Attack, Regroup, Flee), and its behaviour is split into two parts that run at different rates:

- **`Sense`** asks the expensive questions (nearest enemy, enemies vs allies nearby, nearest ally) and stores the answers on the unit as `Target` and `Ally`. It runs once per perception tick, right after the picture is taken, because the answers can't change before the next one.
- **`NextState`** is the transition table: the same priorities the tree encoded, as four `if`s over the cached facts and the unit's own health. Then one `switch` runs the state.

```csharp
if (self.Health < Rules.FleeBelow && self.Target != null)              return Activity.Flee;
if (self.Ally != null && !IsWithin(self, self.Ally, RegroupDistance))  return Activity.Regroup;
if (self.Target != null && self.Target.IsAlive)                        return in range ? Attack : Chase;
return Activity.Patrol;
```

The world, the picture and the LINQ queries are exactly the ones from level 1. Only *when* they run changed.

| At 300 soldiers, 180 frames | Level 1 | Level 2 |
|---|---|---|
| Frames that run the queries | 180 | 18 |
| Soldiers visited by LINQ queries | ≈ 45 million | ≈ 4.5 million |
| Per-unit decision | 8–12 virtual ticks | 4 `if`s and a `switch` |

The decisions are identical because the game rules already said units only see the world 6 times a second. Level 1 honoured that rule and then asked the same questions 10 times per answer.

### Why it's still the same game

The cached `Target` can die between perception ticks. Level 1 found that out every frame with `IsTargetAlive`; here the transition checks `Target.IsAlive` every frame too, because it's cheap and it isn't part of the picture: health changes every frame. That's the general rule for splitting sensing from deciding: **cache what only changes on the timer, re-check what changes every frame**.

### What it costs

The state is now explicit, which is good for debugging (log a transition, show the state over a unit's head) but it means the priority list lives in code instead of in a tree a designer can rearrange. Adding a behaviour means a new enum value, a transition and a `case`.

### The worst frame didn't move

Look at *when* the work happens. Frames 0, 10, 20 and so on do all of the sensing for all 300 soldiers at once, about as much LINQ work as *every* frame of level 1 did. The other 9 frames are nearly free. The average frame fell by about 10×, but the frame time now spikes every 10 frames, and a spike is what the player notices as a hitch.

You could stagger the sensing (a tenth of the units per frame), but that changes when each unit sees the world, which is a game-design change, not an optimization. Level 3 keeps the rules and makes the sensing itself much cheaper.
