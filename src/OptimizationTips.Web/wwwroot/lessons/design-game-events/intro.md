## The ticket

> **GAME-823:** Big battles drop to 20 fps, and the profiler doesn't point at combat at all. Almost all of the frame is in `GameEvents.RaiseDamaged`, inside lambdas from the UI. And when someone moved a constructor call last sprint, the achievement toast started appearing before the hit that earned it reached the combat log. Can we look at how events flow through the game?

The game is a battle between two armies: Knights (the player) and Orcs. Gameplay is small: shots hit units, units die, dead units respawn 45 frames later. Everything else in the game *reacts* to that: health bars above every unit, a scrolling combat log, hit and death sounds, loot and gold, six achievements with pop-up toasts, and an end-of-match scoreboard.

The architecture is the one every tutorial recommends. Gameplay publishes what happened on one **event bus** (`GameEvents`, a set of C# `event`s with `EventArgs` classes) and doesn't know who's listening. Each feature subscribes to the events it cares about and does its work right away. A death raises `Died`; the loot system hears it and raises `LootDropped`; the inventory raises `InventoryChanged`; an achievement unlocks and raises `AchievementUnlocked`; the sound system plays a fanfare. New feature, new listener: gameplay code never changes. It's decoupled, testable and easy to extend.

That was fine with twenty units in the prototype. A big battle has **1,000 units** and about **280 hits per frame**, and each of them is delivered, one at a time, to every listener on the bus, including a thousand health bars that each check "is this about me?". The harness simulates **120 frames** (2 seconds of battle); every level must produce the same hits, kills, gold, sounds, achievements and the same health bars and combat log on screen.

### What you'll learn

- What an `event` invocation really costs when many listeners subscribe, and why "every listener filters every event" is quadratic
- Event queues: small struct events pushed during the frame, processed by each system at a fixed point
- How queues turn a hidden chain of nested callbacks into a frame order you can read in one place
- Batch processing: do the expensive part (text, UI rebuilds) once per thing that changed, not once per event
- What you give up: immediacy, and the "just subscribe" extensibility
