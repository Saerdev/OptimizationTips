### Struct events in per-type queues, one system per concern

The structure changes in two ways.

**1. Events are data, queued, not calls.** `DamageEvent`, `DeathEvent`, `RespawnEvent`, `LootEvent` and `AchievementEvent` are small structs holding unit ids (not references) and numbers. Gameplay pushes them onto one `EventQueue<T>` per type: a plain array that is cleared, not freed, every frame, so after the first frame no event allocates anything. Nothing reacts when an event is pushed.

**2. One system per concern, run in a fixed order.** Instead of a thousand `HealthBar` objects, one `HealthBarSystem` owns all the bars (`float[] Fill`, `string[] Label`, indexed by unit id). Each system has an `Update()` that reads the queues it cares about, and `Game.Run` calls them in one written-down order:

```text
combat → loot → inventory → achievements → health bars → log → sound → stats → toasts
```

A system only runs after every system that produces events it reads: loot reads this frame's deaths, achievements read the inventory that loot just filled, the sound system reads the achievements that were just unlocked.

### Why it's faster

The big one: **a hit no longer visits a thousand listeners.** `HealthBarSystem` loops over the damage queue and does `Refresh(e.Target, ...)`: the event says which bar it's about, and the array index goes straight there. "Who cares about this event?" is answered by the queue's type and the event's ids, not by asking every listener.

| At 1,000 units (f = 120) | Level 1 | Level 2 |
|---|---|---|
| Handler calls per hit | 1,004 delegate calls | 4 loop iterations (bars, log, sound, stats) |
| Allocations per hit | `DamageEventArgs` + 2 strings | 2 strings |
| Sound / stats lookups | string-keyed dictionaries | `int[]` indexed by sound id / unit id |

The work is now **O(f · (h + n))**: per hit, a constant amount; per frame, the respawn check over the units. Each loop runs over one packed array of structs of one type, the same few lines of code for every element, which is the friendliest thing you can hand a CPU.

### The order is now part of the design

In level 1 the order of reactions was whatever order constructors subscribed in. Now it's one list in `Game.Run`, and every system sees a complete, consistent frame: all of this frame's hits, all of its deaths. Nothing changes game state while a system is halfway through its loop.

Results are identical to level 1 because of how the rules are written: gold and kill counts only go up, so an achievement crosses its threshold in the same frame whether you check after every event or after the frame; the sound cap is "4 per sound per frame", which doesn't depend on order; the log only needs the hits in the order they happened, which is the order of the damage queue. **Check your own rules for this before you switch.** If a handler used to change state that later events in the same frame depend on (an achievement that heals, say), queuing changes the outcome, and you have to decide which behaviour is the right one.

### What's still slow

The systems were ported one event at a time: each damage event still rebuilds a label and formats a log line, about **67,000 strings** per run. A bar hit 20 times in a frame is rebuilt 20 times, and only the last one reaches the screen; the log formats 33,287 lines to show 8 of them. Now that each system sees the whole frame's queue at once, it doesn't have to work that way.
