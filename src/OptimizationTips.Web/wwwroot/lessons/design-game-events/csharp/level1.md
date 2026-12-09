### The original: C# events, handled the moment they're raised

Two files. **Game.cs** has the units, the event types and the bus (`GameEvents`), loot and inventory, and the frame loop: respawn the dead, apply each shot, raise `Damaged` and maybe `Died`. **Listeners.cs** has everything that reacts: a `HealthBar` per unit, the `CombatLog`, `SoundSystem`, `StatsTracker`, six `Achievement` subclasses and the `ToastPanel`. Each listener subscribes in its constructor and never talks to gameplay directly. This is the observer pattern by the book, and it reads well: every class does one thing.

The letters for this lesson: **f** frames (120), **n** units (1,000), **h** hits per frame (about 280).

### Problem 1: every hit reaches every listener

`Damaged?.Invoke(this, e)` calls every delegate in the invocation list, in order, synchronously. Who is on that list?

| Subscribed to `Damaged` | Count |
|---|---|
| Health bars (one per unit) | 1,000 |
| Combat log, sound, stats, Heavy Hitter | 4 |

Each hit is about one unit, so 999 of the health bars run their lambda just to find out `e.Target.Id != unitId` and return. Over the run that's:

| At 1,000 units (f = 120) | |
|---|---|
| Hits | 33,287 |
| Delegate calls for `Damaged` | ≈ 33.4 million |
| ...that did something useful | ≈ 133,000 (0.4%) |

Each call is cheap, a few nanoseconds: an indirect call through the delegate, the closure, a property read and a compare. But it's **O(f · h · n)**: double the army and you get twice the hits *and* twice the bars, four times the work. That's the bulk of the time on the clock.

Why not subscribe each bar to its own unit instead? You could, and for the bars it fixes this. But it couples the UI to gameplay objects again, and it only fixes one listener: the general problem is that the bus delivers by "everyone, now", and each listener has to work out whether it cares.

### Problem 2: every event does its work immediately, per event

Every hit also allocates a `DamageEventArgs`, rebuilds a health label string (`"412/650"`), formats a combat log line, and does four string-keyed dictionary operations in the sound system and two in the stats. That's about **67,000 strings and 33,000 `EventArgs` objects** for a log window that shows 8 lines and bars that are drawn once per frame. A unit that takes 20 hits in a frame gets its label rebuilt 20 times; only the last one is ever seen.

### Problem 3: nobody can say what order things happen in

A death raises `Died`, whose handlers raise `LootDropped`, whose handler raises `InventoryChanged`, which can raise `AchievementUnlocked`, which plays a sound and shows a toast: four levels deep, all inside the attack loop. The order of all this is the order in which constructors happened to subscribe. Move one line in `Game.Run` and the toast appears before the hit that earned it is logged. A handler that changes game state mid-dispatch (say, an achievement that heals the party) would change the outcome of the shots that follow it in the same frame.

### In frames

Natively this is well under **1 ms per frame** (0.6–0.8 ms on a desktop), which looks harmless. The browser's WebAssembly interpreter is 10–60× slower, so the same events cost between a third and two full frame budgets, before anything is drawn. Press **Run** and look at the per-frame bar.

> **Spot it in code review:** many instances subscribing to one shared event and filtering with `if (e.X != this.x) return;`, events raised inside loops that run hundreds of times a frame, `EventArgs` classes and string formatting in handlers, and handlers that raise further events.
